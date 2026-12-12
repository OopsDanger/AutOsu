using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class KeysOnlyPlayback
{
	public static async Task<GameSnapshot> Run(KeysOnlyPlan plan, long afterSequence, OpeningOptions options, Func<PassiveFrame> read, Action guard, Func<Vec> actualCursor, KeyboardSession session, IKeyboardSink auxiliary, Func<bool> spaceHeld, Action<OpeningDiagnostic> diagnostic, Action<KeyDispatch> dispatched, Action<SkippedKey> skipped, Action<ClockDecision, ClockObservation>? trace, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, Action<OwnedKeyPulse?>? registerPulse = null, Action<KeysOnlyAccuracySummary>? accuracyResult = null, Action<KeysOnlyJitterSummary>? jitterResult = null)
	{
		Beatmap map = plan.Map;
		double rate = ModRules.Rate(plan.Mods);
		PassiveRunGate lifecycle = new PassiveRunGate(map.Hash, plan.Mods, map.Objects[0].Start, map.Duration, afterSequence, ControlMode.KeysOnly);
		KeysOnlyController controller = new KeysOnlyController(plan);
		OpeningPolicy opening = new OpeningPolicy(options);
		OwnedKeyPulse pulse = new OwnedKeyPulse(auxiliary, 32);
		registerPulse?.Invoke(pulse);
		bool resume = true;
		double? firstTickSong = null;
		bool nfHealthObserved = false;
		bool tailReported = false;
		double? previousWall = null;
		double? endingAt = null;
		double? manualNavigationAt = null;
		Exception failure = null;
		diagnostic(new OpeningDiagnostic("wander-disabled", 0.0, "keys-only never moves the cursor"));
		try
		{
			while (true)
			{
				ct.ThrowIfCancellationRequested();
				guard();
				PassiveFrame passiveFrame = read();
				pulse.Tick(passiveFrame.WallMs);
				if (!passiveFrame.Connected || passiveFrame.StateAge > 1000.0)
				{
					throw new IOException("仅按键状态服务断开或数据过期，已停止输入。");
				}
				ClockObservation clock = passiveFrame.Clock;
				double estimated = clock.Estimated;
				if (passiveFrame.RetryKey)
				{
					throw new IOException("用户手动重试，仅按键队列已停止。");
				}
				if (passiveFrame.ExitKey || clock.Context.Paused.GetValueOrDefault())
				{
					manualNavigationAt = clock.Raw;
				}
				if (manualNavigationAt.HasValue)
				{
					double valueOrDefault = manualNavigationAt.GetValueOrDefault();
					if (clock.Context.State == 2 && !clock.Context.Paused.GetValueOrDefault() && !passiveFrame.ExitKey && clock.Raw > valueOrDefault + 50.0 * rate)
					{
						manualNavigationAt = null;
					}
				}
				bool flag = manualNavigationAt.HasValue;
				if (flag)
				{
					int state = clock.Context.State;
					bool flag2 = ((state == 5 || state == 7) ? true : false);
					flag = flag2;
				}
				if (flag)
				{
					throw new IOException("用户手动退出，本项保留未完成。");
				}
				ClockDecision clockDecision = lifecycle.Step(clock, passiveFrame.WallMs, passiveFrame.SampleAge, passiveFrame.AdvanceAge, passiveFrame.Frequency);
				trace?.Invoke(clockDecision, clock);
				if (clockDecision.Phase == PlaybackPhase.Stopped)
				{
					throw new IOException(ClockStopText.Describe(clockDecision.Reason, "仅按键保护停止："));
				}
				if (clockDecision.Phase == PlaybackPhase.Finished)
				{
					session.Release();
					pulse.Release();
					return clock.Context;
				}
				if (clock.Context.Failed && plan.Mods.HasFlag(Mods.NF) && !nfHealthObserved)
				{
					nfHealthObserved = true;
					diagnostic(new OpeningDiagnostic("nf-health-depleted", estimated, "zero HP hint under NF; other protections remain active"));
				}
				flag = clockDecision.Rejoin;
				PlaybackPhase phase;
				if (!flag)
				{
					phase = clockDecision.Phase;
					bool flag2 = ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused || phase == PlaybackPhase.WaitingResult) ? true : false);
					flag = flag2;
				}
				bool flag3 = flag;
				if (clockDecision.Reason.Contains("intro skip; synchronizing"))
				{
					flag3 = true;
					diagnostic(new OpeningDiagnostic("skip-observed", estimated, clockDecision.Reason));
				}
				if (flag3)
				{
					session.Apply(controller.Suspend(estimated), ct, dispatched);
					session.Release();
					pulse.Release();
					resume = true;
				}
				if (previousWall.HasValue)
				{
					double valueOrDefault2 = previousWall.GetValueOrDefault();
					if (passiveFrame.WallMs - valueOrDefault2 > 50.0 && !flag3 && lifecycle.FirstObjectReached)
					{
						throw new IOException("仅按键线程停顿超过 50ms，已停止以避免补发。");
					}
				}
				previousWall = passiveFrame.WallMs;
				double num = plan.TailMarginRealMs * rate;
				phase = clockDecision.Phase;
				flag = ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused || phase == PlaybackPhase.WaitingResult) ? true : false);
				if (!flag && (plan.Map.Client != GameClientKind.Lazer || estimated < map.Duration + num))
				{
					bool attempted = opening.Attempted;
					if (opening.TrySkip(estimated, map.Objects[0].Start, map.PreemptMs, rate, synchronized: true, lifecycle.FirstObjectReached, spaceHeld()))
					{
						bool flag4 = pulse.Start(passiveFrame.WallMs, spaceHeld());
						diagnostic(new OpeningDiagnostic("automatic-skip", estimated, flag4 ? "one owned Space pulse" : "user-held Space; waiting normally"));
					}
					else if (!attempted && opening.Attempted)
					{
						diagnostic(new OpeningDiagnostic("automatic-skip", estimated, "user-held Space; waiting normally"));
					}
					Vec cursor = actualCursor();
					if (!cursor.IsFinite)
					{
						throw new IOException("无法读取有效光标位置，仅按键已停止。");
					}
					if (resume)
					{
						controller.Resume(estimated);
						resume = false;
					}
					if (!firstTickSong.HasValue)
					{
						// 诊断用：首帧比第一个音符早/晚多少。晚 30ms 就会掉 300，晚 60ms 就出 Miss，
						// 晚 150ms 会被判过期——所以这个差值决定"很靠前的首音符"能不能打到。
						firstTickSong = estimated;
						double leadIn = estimated - map.Objects[0].Start;
						AppLog.Info("keys-only-startup", (leadIn >= 0.0) ? ("首帧晚于首音符 " + leadIn.ToString("F0") + "ms") : ("首帧早于首音符 " + (0.0 - leadIn).ToString("F0") + "ms"), new
						{
							FirstObjectStart = map.Objects[0].Start,
							FirstTickSong = estimated,
							DeltaMs = leadIn,
							Phase = clockDecision.Phase.ToString(),
							SampleAgeMs = passiveFrame.SampleAge,
							AdvanceAgeMs = passiveFrame.AdvanceAge
						});
					}
					KeyUpdate keyUpdate = controller.Update(estimated, cursor, session.UserHeldMask(), ((object)plan.Accuracy == null) ? null : KeysOnlyJudgements.From(clock.Context));
					foreach (SkippedKey item3 in keyUpdate.Skipped)
					{
						skipped(item3);
					}
					session.Apply(keyUpdate, ct, dispatched);
				}
				if (plan.Map.Client == GameClientKind.Lazer && estimated >= map.Duration + num)
				{
					session.Release();
				}
				if (!tailReported)
				{
					double? tailNotePress = controller.TailNotePress;
					if (tailNotePress.HasValue)
					{
						double valueOrDefault3 = tailNotePress.GetValueOrDefault();
						tailReported = true;
						diagnostic(new OpeningDiagnostic("tail-note", valueOrDefault3, $"target={controller.TailNoteStart:F1}; afterEnd={valueOrDefault3 - controller.TailNoteStart:F1}"));
					}
				}
				if (clock.Raw >= map.Duration && clockDecision.Phase != PlaybackPhase.Paused)
				{
					endingAt.GetValueOrDefault();
					if (!endingAt.HasValue)
					{
						double wallMs = passiveFrame.WallMs;
						endingAt = wallMs;
					}
				}
				if (endingAt.HasValue)
				{
					double valueOrDefault4 = endingAt.GetValueOrDefault();
					if (passiveFrame.WallMs - valueOrDefault4 > 60000.0 && clockDecision.Phase != PlaybackPhase.Paused)
					{
						break;
					}
				}
				await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
			}
			throw new IOException("未确认本局正常结束，仅按键项保留未完成。");
		}
		catch (Exception ex)
		{
			failure = ex;
			throw;
		}
		finally
		{
			List<Exception> list = new List<Exception>();
			try
			{
				session.Dispose();
			}
			catch (Exception item)
			{
				list.Add(item);
			}
			try
			{
				pulse.Dispose();
			}
			catch (Exception item2)
			{
				list.Add(item2);
			}
			registerPulse?.Invoke(null);
			KeysOnlyAccuracySummary accuracySummary = controller.AccuracySummary;
			if ((object)accuracySummary != null)
			{
				accuracyResult?.Invoke(accuracySummary);
			}
			KeysOnlyJitterSummary jitterSummary = controller.JitterSummary;
			if ((object)jitterSummary != null)
			{
				jitterResult?.Invoke(jitterSummary);
			}
			if (list.Count > 0)
			{
				AggregateException ex2 = new AggregateException("软件持键释放未确认。", list);
				if (failure == null)
				{
					throw ex2;
				}
				failure.Data["InputReleaseFailure"] = ex2.GetType().Name;
				AppLog.Fault(ex2, "input-release");
			}
		}
	}
}
