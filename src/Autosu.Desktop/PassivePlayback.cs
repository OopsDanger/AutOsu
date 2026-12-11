using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class PassivePlayback
{
	internal static void RequireWindow(WindowDisplayObservation baseline, WindowDisplayObservation current)
	{
		current.RequireVisible();
		if (current.Client != baseline.Client || ((object)baseline.Output != null && (object)current.Output != null && current.Output != baseline.Output))
		{
			throw new IOException("游戏窗口或显示布局已变化，已停止练习／观看队列。");
		}
	}

	public static async Task<GameSnapshot> Run(Beatmap map, Mods mods, long afterSequence, OpeningOptions options, Func<PassiveFrame> read, Action guard, IInputSink openingSink, Func<bool> spaceHeld, Action<OpeningDiagnostic> diagnostic, Action<ClockDecision, ClockObservation>? trace, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, Action<OwnedKeyPulse?>? registerPulse = null)
	{
		PassiveRunGate lifecycle = new PassiveRunGate(map.Hash, mods, map.Objects[0].Start, map.Duration, afterSequence);
		OpeningPolicy opening = new OpeningPolicy(options);
		OwnedKeyPulse pulse = new OwnedKeyPulse(openingSink, 32);
		registerPulse?.Invoke(pulse);
		double? endingAt = null;
		double? manualNavigationAt = null;
		Exception originalFailure = null;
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
					throw new IOException("练习／观看状态服务断开或数据过期，已停止队列。");
				}
				ClockObservation clock = passiveFrame.Clock;
				if (passiveFrame.RetryKey)
				{
					throw new IOException("用户手动重试，本次队列已停止；不会接管新一局。");
				}
				if (passiveFrame.ExitKey || clock.Context.Paused.GetValueOrDefault())
				{
					manualNavigationAt = clock.Raw;
				}
				if (manualNavigationAt.HasValue)
				{
					double valueOrDefault = manualNavigationAt.GetValueOrDefault();
					if (clock.Context.State == 2 && !clock.Context.Paused.GetValueOrDefault() && !passiveFrame.ExitKey && clock.Raw > valueOrDefault + 50.0 * ModRules.Rate(mods))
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
					throw new IOException(ClockStopText.Describe(clockDecision.Reason, "练习／观看保护停止："));
				}
				if (clockDecision.Phase == PlaybackPhase.Finished)
				{
					pulse.Release();
					return clock.Context;
				}
				if (clockDecision.Reason.Contains("intro skip; synchronizing"))
				{
					pulse.Release();
					diagnostic(new OpeningDiagnostic("skip-observed", clock.Raw, clockDecision.Reason));
				}
				PlaybackPhase phase = clockDecision.Phase;
				if ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused || phase == PlaybackPhase.WaitingResult) ? true : false)
				{
					pulse.Release();
				}
				else
				{
					bool attempted = opening.Attempted;
					phase = clockDecision.Phase;
					flag = (uint)(phase - 1) <= 1u;
					bool synchronized = flag;
					if (opening.TrySkip(clock.Raw, map.Objects[0].Start, map.PreemptMs, ModRules.Rate(mods), synchronized, lifecycle.FirstObjectReached, spaceHeld()))
					{
						bool flag3 = pulse.Start(passiveFrame.WallMs, spaceHeld());
						diagnostic(new OpeningDiagnostic("automatic-skip", clock.Raw, flag3 ? "one owned Space pulse" : "user-held Space; waiting normally"));
					}
					else if (!attempted && opening.Attempted)
					{
						diagnostic(new OpeningDiagnostic("automatic-skip", clock.Raw, "user-held Space; waiting normally"));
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
					double valueOrDefault2 = endingAt.GetValueOrDefault();
					if (passiveFrame.WallMs - valueOrDefault2 > 60000.0 && clockDecision.Phase != PlaybackPhase.Paused)
					{
						break;
					}
				}
				await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(8, ct);
			}
			throw new IOException("播放已到谱面末尾，但未确认正常结束转换；未标记完成。");
		}
		catch (Exception ex)
		{
			originalFailure = ex;
			throw;
		}
		finally
		{
			try
			{
				pulse.Dispose();
			}
			catch (Exception ex2) when (originalFailure != null)
			{
				originalFailure.Data["AuxiliaryReleaseFailure"] = ex2.GetType().Name;
				AppLog.Fault(ex2, "input-release", new
				{
					Original = ResultStore.Redact(originalFailure.Message)
				});
			}
			finally
			{
				registerPulse?.Invoke(null);
			}
		}
	}
}
