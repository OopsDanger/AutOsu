using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class AimOnlyPlayback
{
	public static async Task<GameSnapshot> Run(AimOnlyPlan plan, long afterSequence, OpeningOptions options, Func<PassiveFrame> read, Action guard, Func<Vec> actualCursor, Func<Vec, Vec> toScreen, Vec minimum, Vec maximum, MouseSession mouse, IInputSink auxiliary, Func<bool> spaceHeld, Action<OpeningDiagnostic> diagnostic, Action<EntryDiagnostic> joined, Action<Vec> moved, Action<ClockDecision, ClockObservation>? trace, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, Action<OwnedKeyPulse?>? registerPulse = null)
	{
		Beatmap map = plan.Map;
		double rate = ModRules.Rate(plan.Mods);
		double visibility = map.Objects[0].Start - map.PreemptMs;
		PassiveRunGate lifecycle = new PassiveRunGate(map.Hash, plan.Mods, map.Objects[0].Start, map.Duration, afterSequence, ControlMode.AimOnly);
		OpeningPolicy opening = new OpeningPolicy(options);
		OwnedKeyPulse pulse = new OwnedKeyPulse(auxiliary, 32);
		registerPulse?.Invoke(pulse);
		CursorJoin join = null;
		OpeningWander wander = null;
		bool wanderDecided = false;
		bool nfHealthObserved = false;
		bool initialEntry = true;
		double? previousWall = null;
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
					throw new IOException("仅瞄准状态服务断开或数据过期，已停止移动。");
				}
				ClockObservation clock = passiveFrame.Clock;
				double estimated = clock.Estimated;
				if (clock.Context.State == 2 && clock.Context.Failed && plan.Mods.HasFlag(Mods.NF) && !nfHealthObserved)
				{
					nfHealthObserved = true;
					diagnostic(new OpeningDiagnostic("nf-health-depleted", estimated, "zero HP hint under NF; clock and state protections remain active"));
				}
				if (passiveFrame.RetryKey)
				{
					throw new IOException("用户手动重试，仅瞄准队列已停止。");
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
					throw new IOException(ClockStopText.Describe(clockDecision.Reason, "仅瞄准保护停止："));
				}
				if (clockDecision.Phase == PlaybackPhase.Finished)
				{
					mouse.Stop();
					pulse.Release();
					return clock.Context;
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
					pulse.Release();
					join = null;
					wander = null;
					wanderDecided = false;
				}
				if (previousWall.HasValue)
				{
					double valueOrDefault2 = previousWall.GetValueOrDefault();
					if (passiveFrame.WallMs - valueOrDefault2 > 50.0 && !flag3 && join != null)
					{
						throw new IOException("仅瞄准线程停顿超过 50ms，已停止以避免跳跃补点。");
					}
				}
				previousWall = passiveFrame.WallMs;
				phase = clockDecision.Phase;
				flag = ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused || phase == PlaybackPhase.WaitingResult) ? true : false);
				if (!flag && (plan.Map.Client != GameClientKind.Lazer || estimated < map.Duration))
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
					if (join == null)
					{
						if (!wanderDecided)
						{
							wanderDecided = true;
							Vec vec = actualCursor();
							double num = (visibility - estimated) / rate;
							double num2 = 1000.0 * Math.Max(0.15, Math.Max(1.875 * Vec.Distance(vec, map.Objects[0].Position) / (plan.Profile.MaxSpeed * 0.7), Math.Sqrt(5.774 * Vec.Distance(vec, map.Objects[0].Position) / (plan.Profile.MaxAcceleration * 0.5))));
							bool flag5 = vec.X >= minimum.X && vec.X <= maximum.X && vec.Y >= minimum.Y && vec.Y <= maximum.Y;
							if (options.HumanWander && !lifecycle.FirstObjectReached && num >= 1000.0 && flag5 && map.PreemptMs / rate >= num2 + 200.0)
							{
								wander = new OpeningWander(vec, estimated, visibility, rate, plan.Profile.Seed, minimum, maximum);
								diagnostic(new OpeningDiagnostic("wander-start", estimated, "aim-only shared human opening"));
							}
							else
							{
								diagnostic(new OpeningDiagnostic("wander-cancel", estimated, "disabled, short intro, resumed, outside viewport or insufficient entry margin"));
							}
						}
						if (estimated < plan.PerceivedTimes[0])
						{
							if (wander != null)
							{
								Vec vec2 = toScreen(wander.At(estimated));
								if (mouse.Move(vec2, ct))
								{
									moved(vec2);
								}
							}
						}
						else
						{
							Vec initial = actualCursor();
							Stopwatch stopwatch = Stopwatch.StartNew();
							join = CursorJoin.Build(plan, initial, estimated, initialEntry);
							initialEntry = false;
							if (stopwatch.ElapsedMilliseconds > 40)
							{
								throw new IOException("仅瞄准接入初始化超过预算，已停止。");
							}
							joined(new EntryDiagnostic(join.Start, join.End, initial, join.MissedObjects));
							diagnostic(new OpeningDiagnostic("human-join", estimated, "actual cursor; no centre waypoint"));
							wander = null;
							diagnostic(new OpeningDiagnostic("entry-scheduled", estimated, $"start={join.Start:F1}; end={join.End:F1}; first={map.Objects[0].Start:F1}; affected={join.MissedObjects.Count}"));
						}
					}
					if (join != null && estimated >= join.Start && estimated <= map.Duration + 300.0)
					{
						Vec vec3 = toScreen((estimated < join.End) ? join.At(estimated) : plan.At(estimated));
						if (mouse.Move(vec3, ct))
						{
							moved(vec3);
						}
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
					double valueOrDefault3 = endingAt.GetValueOrDefault();
					if (passiveFrame.WallMs - valueOrDefault3 > 60000.0 && clockDecision.Phase != PlaybackPhase.Paused)
					{
						break;
					}
				}
				await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
			}
			throw new IOException("未确认本局正常结束，仅瞄准项保留未完成。");
		}
		catch (Exception ex)
		{
			originalFailure = ex;
			throw;
		}
		finally
		{
			mouse.Stop();
			try
			{
				pulse.Dispose();
			}
			catch (Exception ex2) when (originalFailure != null)
			{
				originalFailure.Data["AuxiliaryReleaseFailure"] = ex2.GetType().Name;
				AppLog.Fault(ex2, "input-release");
			}
			finally
			{
				registerPulse?.Invoke(null);
			}
		}
	}
}
