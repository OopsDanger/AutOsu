using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class LazerPlayback
{
	internal static Vec Aim(PlayPlan plan, double song, double leadMs = 25.0)
	{
		PlayPlan plan2 = plan;
		HitObject hitObject = plan2.Map.Objects.FirstOrDefault((HitObject o) => o.Start > song && o.Start - song <= leadMs * ModRules.Rate(plan2.Mods));
		if (hitObject != null && plan2.Map.Objects.LastOrDefault((HitObject o) => o.Start <= song && o.Kind != 0 && o.End > song) == null)
		{
			return hitObject.Position;
		}
		return MechanicalPlanner.Position(plan2.Map, plan2.Mods, song);
	}

	internal static async Task<LazerPlaybackOutcome> Run(PlayPlan plan, ClockObservation armed, Func<LazerFrame> read, Action guard, Func<Vec> cursor, Func<Vec, Vec> toScreen, InputSession session, Action<KeyDispatch> dispatch, Action<ClockDecision>? phase, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, GameSnapshot? inputReady = null, Action? inputComplete = null)
	{
		Action<KeyDispatch> dispatch2 = dispatch;
		LazerRunGate gate;
		long presses;
		long releases;
		List<SkippedKey> skipped;
		if (armed.Context.Client == GameClientKind.Lazer && armed.Context.State == 5)
		{
			LazerTelemetry lazer = armed.Context.Lazer;
			if ((object)lazer != null)
			{
				gate = new LazerRunGate(plan.Map.Hash, lazer.Version, plan.Map.Objects[0].Start, plan.Map.Duration, armed.Sequence);
				GameSnapshot inputContext = inputReady ?? armed.Context;
				LazerReadiness.RequireSameIdentity(inputContext, plan.Map.Hash, lazer.Version);
				MechanicalTimeline timeline = new MechanicalTimeline(plan);
				bool synchronized = false;
				bool completedInput = false;
				double? previousWall = null;
				PlaybackPhase? previousPhase = null;
				double inputEnd = Math.Max(plan.Map.Duration, plan.KeyIntervals.Select((PlannedKeyInterval k) => k.End).DefaultIfEmpty(plan.Map.Duration).Max());
				long moves = 0L;
				presses = 0L;
				releases = 0L;
				skipped = new List<SkippedKey>();
				Exception primary = null;
				session.Moved += delegate
				{
					moves++;
				};
				session.Released += delegate
				{
					releases++;
				};
				try
				{
					while (true)
					{
						ct.ThrowIfCancellationRequested();
						guard();
						LazerFrame lazerFrame = read();
						GameSnapshot context = lazerFrame.Clock.Context;
						if (context.State == 7)
						{
							session.Release();
						}
						if (!context.GameFolder.Equals(armed.Context.GameFolder, StringComparison.OrdinalIgnoreCase))
						{
							throw new InvalidOperationException("Lazer reader instance changed.");
						}
						if (!lazerFrame.Connected || lazerFrame.SampleAge > 250.0)
						{
							throw new InvalidOperationException("Lazer service or clock unavailable.");
						}
						int state = context.State;
						if ((state == 2 || state == 5) ? true : false)
						{
							IReadOnlyList<string> readOnlyList = LazerReadiness.Check(context, context.State == 5, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), context.State == 2 && !completedInput);
							if (readOnlyList.Count > 0)
							{
								throw new InvalidOperationException("Lazer input capability changed: " + string.Join(",", readOnlyList));
							}
							if (!completedInput && context.State == 2 && (context.K1 != inputContext.K1 || context.K2 != inputContext.K2))
							{
								throw new InvalidOperationException("Lazer hit keys changed.");
							}
						}
						ClockDecision clockDecision = gate.Step(lazerFrame.Clock, lazerFrame.WallMs, lazerFrame.SampleAge, lazerFrame.AdvanceAge, lazerFrame.Frequency);
						if (previousPhase != clockDecision.Phase || clockDecision.Rejoin)
						{
							phase?.Invoke(clockDecision);
							previousPhase = clockDecision.Phase;
						}
						if (clockDecision.Phase == PlaybackPhase.Finished)
						{
							session.Release();
							return new LazerPlaybackOutcome(context, gate.Started, moves, presses, releases, skipped);
						}
						if (completedInput)
						{
							session.Release();
							if (lazerFrame.Clock.Raw > inputEnd + 15000.0)
							{
								throw new InvalidOperationException("Lazer results not observed after input completion.");
							}
							await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
							continue;
						}
						int num;
						if (previousWall.HasValue)
						{
							double valueOrDefault = previousWall.GetValueOrDefault();
							if (lazerFrame.WallMs - valueOrDefault > 50.0)
							{
								num = (gate.Started ? 1 : 0);
								goto IL_0581;
							}
						}
						num = 0;
						goto IL_0581;
						IL_0581:
						if (((uint)num & (synchronized ? 1u : 0u)) != 0 && clockDecision.Phase != PlaybackPhase.Paused)
						{
							throw new InvalidOperationException("Lazer input loop stalled; refusing backlog.");
						}
						previousWall = lazerFrame.WallMs;
						PlaybackPhase phase2 = clockDecision.Phase;
						if ((phase2 == PlaybackPhase.WaitingClock || phase2 == PlaybackPhase.Paused || phase2 == PlaybackPhase.WaitingResult) ? true : false)
						{
							session.Release();
							synchronized = false;
							await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
							continue;
						}
						double estimated = lazerFrame.Clock.Estimated;
						if (clockDecision.Rejoin || !synchronized)
						{
							session.Release();
							if (!cursor().IsFinite)
							{
								throw new InvalidOperationException("Actual cursor unavailable.");
							}
							timeline.Resume(estimated);
							synchronized = true;
						}
						if (estimated >= plan.Map.Objects[0].Start - plan.Map.PreemptMs)
						{
							KeyUpdate keyUpdate = timeline.Update(estimated);
							BoundSkips(keyUpdate.Skipped);
							foreach (KeyDispatch change in keyUpdate.Changes)
							{
								ct.ThrowIfCancellationRequested();
								guard();
								Vec arg = ((change.Down && change.Reason != "resume hold") ? plan.Map.Objects[change.ObjectIndex].Position : MechanicalPlanner.Position(plan.Map, plan.Mods, estimated));
								session.Apply(toScreen(arg), new KeyUpdate(0, new global::_003C_003Ez__ReadOnlySingleElementList<KeyDispatch>(change), Array.Empty<SkippedKey>()), ct, Sent);
							}
							if (estimated >= inputEnd && keyUpdate.Mask == 0)
							{
								session.Release();
								completedInput = true;
								inputComplete?.Invoke();
								await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
								continue;
							}
							if (estimated <= plan.Map.Duration)
							{
								session.Apply(toScreen(Aim(plan, estimated)), new KeyUpdate(0, Array.Empty<KeyDispatch>(), Array.Empty<SkippedKey>()), ct, Sent);
							}
						}
						if (estimated > plan.Map.Duration + 60000.0)
						{
							break;
						}
						await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
					}
					throw new InvalidOperationException("Lazer result transition not observed.");
				}
				catch (Exception ex)
				{
					primary = ex;
					throw;
				}
				finally
				{
					try
					{
						session.Dispose();
					}
					catch (Exception ex2)
					{
						if (primary == null)
						{
							throw;
						}
						primary.Data["InputReleaseFailure"] = ex2.GetType().Name;
					}
				}
			}
		}
		throw new InvalidOperationException("Arm only on a confirmed lazer song-select snapshot.");
		void BoundSkips(IEnumerable<SkippedKey> items)
		{
			foreach (SkippedKey item in items)
			{
				if (skipped.Count < 1024)
				{
					skipped.Add(item);
				}
			}
		}
		void Sent(KeyDispatch e)
		{
			if (e.Down)
			{
				presses++;
				gate.MarkPressed();
			}
			else
			{
				releases++;
			}
			dispatch2(e);
		}
	}
}
