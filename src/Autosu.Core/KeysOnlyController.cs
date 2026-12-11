using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class KeysOnlyController
{
	private sealed class Pending
	{
		public TapTarget Target;

		public bool HeadDone;

		public bool RecoveryUsed;

		public bool ConflictReported;

		public bool Restoring;

		public KeysOnlyTiming? Timing;

		public double? DelayDue;

		public double DelayReady;

		public double DelaySample;

		public bool DelayHead;

		public Pending(TapTarget target)
		{
			Target = target;
		}
	}

	private sealed record Hold(Pending Owner, int Side, double End);

	[CompilerGenerated]
	private KeysOnlyPlan _003Cplan_003EP;

	private readonly List<Pending> active;

	private readonly Hold?[] held;

	private readonly double[] released;

	private int next;

	private int lastSide;

	private double previous;

	private readonly List<SkippedKey> suspendedSkips;

	private readonly KeysOnlyAccuracyController? accuracy;

	private readonly Dictionary<int, double> nextHead;

	private readonly Random jitterRandom;

	private readonly Random tailRandom;

	public double? TailNoteStart;

	public double? TailNotePress;

	private readonly Random holdRandom;

	private int tailDraws;

	private double tailSum;

	private double tailMaximum;

	private readonly List<KeysOnlyJitterDecision> jitterDecisions;

	private int jitterDraws;

	private int jitterPresses;

	private int jitterSkipped;

	private bool jitterTruncated;

	private Vec? previousCursor;

	private double cursorTime;

	public KeysOnlyTailLiftSummary? TailLiftSummary
	{
		get
		{
			if ((object)_003Cplan_003EP.TailLift == null)
			{
				return null;
			}
			return new KeysOnlyTailLiftSummary(tailDraws, (tailDraws == 0) ? 0.0 : (tailSum / (double)tailDraws), tailMaximum);
		}
	}

	public KeysOnlyJitterSummary? JitterSummary
	{
		get
		{
			KeysOnlyJitter jitter = _003Cplan_003EP.Jitter;
			if ((object)jitter == null)
			{
				return null;
			}
			return new KeysOnlyJitterSummary(jitter.MaximumMsReal, jitter.Seed, jitterDraws, jitterPresses, jitterSkipped, jitterDraws - jitterPresses - jitterSkipped, jitterDecisions.ToArray(), jitterTruncated)
			{
				Direction = jitter.Direction,
				Shape = jitter.Shape,
				PeakMsReal = jitter.PeakMsReal
			};
		}
	}

	public KeysOnlyAccuracySummary? AccuracySummary => accuracy?.Summary;

	public KeysOnlyController(KeysOnlyPlan plan)
	{
		_003Cplan_003EP = plan;
		active = new List<Pending>();
		held = new Hold[2];
		released = new double[2]
		{
			double.NegativeInfinity,
			double.NegativeInfinity
		};
		lastSide = 1;
		previous = double.NegativeInfinity;
		suspendedSkips = new List<SkippedKey>();
		accuracy = (((object)_003Cplan_003EP.Accuracy == null) ? null : new KeysOnlyAccuracyController(_003Cplan_003EP));
		nextHead = _003Cplan_003EP.Targets.Select((TapTarget t, int i) => (Index: t.Object.Index, Next: (i + 1 < _003Cplan_003EP.Targets.Count) ? _003Cplan_003EP.Targets[i + 1].Object.Start : double.PositiveInfinity)).ToDictionary(((int Index, double Next) x) => x.Index, ((int Index, double Next) x) => x.Next);
		jitterRandom = new Random(_003Cplan_003EP.Jitter?.Seed ?? 0);
		tailRandom = new Random(_003Cplan_003EP.TailLift?.Seed ?? 0);
		holdRandom = new Random(_003Cplan_003EP.Hold?.Seed ?? 0);
		jitterDecisions = new List<KeysOnlyJitterDecision>();
		cursorTime = double.NaN;
	}

	private double SliderRelease(HitObject o, double pressTime, KeysOnlyTailLift lift, double rate)
	{
		double num = lift.Sample(tailRandom);
		tailDraws++;
		tailSum += num;
		tailMaximum = Math.Max(tailMaximum, Math.Abs(num));
		double min = Math.Min(pressTime + _003Cplan_003EP.TapHoldMsReal * rate, o.End);
		// A late lift may never reach into the next object or past the map end.
		double ceiling = o.End;
		if (num > 0.0)
		{
			double next = nextHead.TryGetValue(o.Index, out var nextStart) ? nextStart : double.PositiveInfinity;
			ceiling = Math.Min(next - _003Cplan_003EP.ReleaseGapMsReal, _003Cplan_003EP.Map.Duration);
		}
		return Math.Clamp(o.End + num, min, Math.Max(ceiling, min));
	}

	private void FinishDelay(Pending p, double time, bool sent, string reason)
	{
		double? delayDue = p.DelayDue;
		if (delayDue.HasValue)
		{
			double valueOrDefault = delayDue.GetValueOrDefault();
			if (sent)
			{
				jitterPresses++;
			}
			else
			{
				jitterSkipped++;
			}
			if (jitterDecisions.Count < 1024)
			{
				jitterDecisions.Add(new KeysOnlyJitterDecision(p.Target.Object.Index, p.DelayHead ? "head" : ((p.Target.Object.Kind == ObjectKind.Spinner) ? "spinner" : "slider recovery"), p.DelaySample, p.DelayReady, valueOrDefault, sent ? new double?(time) : null, sent ? new double?((time - p.DelayReady) / ModRules.Rate(_003Cplan_003EP.Mods)) : null, reason));
			}
			else
			{
				jitterTruncated = true;
			}
			p.DelayDue = null;
		}
	}

	public KeyUpdate Suspend(double time)
	{
		List<KeyDispatch> list = new List<KeyDispatch>();
		for (int i = 0; i < 2; i++)
		{
			Hold hold = held[i];
			if ((object)hold != null)
			{
				list.Add(new KeyDispatch(hold.Owner.Target.Object.Index, i, Down: false, time, "pause release"));
				held[i] = null;
				released[i] = time;
				if (hold.Owner.Target.Object.Kind != 0)
				{
					hold.Owner.RecoveryUsed = false;
					hold.Owner.Restoring = true;
				}
			}
		}
		previousCursor = null;
		cursorTime = double.NaN;
		previous = time;
		return new KeyUpdate(0, list, Array.Empty<SkippedKey>());
	}

	public void Resume(double time)
	{
		if (held.Any((Hold h) => (object)h != null))
		{
			throw new InvalidOperationException("Suspend owned keys before resume.");
		}
		while (next < _003Cplan_003EP.Targets.Count && _003Cplan_003EP.Targets[next].Object.Start < time)
		{
			TapTarget tapTarget = _003Cplan_003EP.Targets[next++];
			Pending pending = new Pending(tapTarget)
			{
				HeadDone = (tapTarget.Object.Kind == ObjectKind.Spinner || tapTarget.HeadDeadline <= time),
				Restoring = true
			};
			if ((pending.Target.Object.Kind == ObjectKind.Circle) ? (pending.Target.HeadDeadline > time) : (pending.Target.Object.End > time))
			{
				active.Add(pending);
				continue;
			}
			suspendedSkips.Add(new SkippedKey(pending.Target.Object.Index, "expired at resume"));
			if (tapTarget.Object.Kind == ObjectKind.Circle)
			{
				accuracy?.Predicted(tapTarget.Object, 0);
			}
		}
		foreach (Pending item in active.Where((Pending p) => p.Target.Object.Kind == ObjectKind.Circle && !p.HeadDone && p.Target.HeadDeadline <= time))
		{
			FinishDelay(item, time, sent: false, "expired at resume");
			item.HeadDone = true;
			accuracy?.Predicted(item.Target.Object, 0);
			suspendedSkips.Add(new SkippedKey(item.Target.Object.Index, "circle skipped on resume"));
		}
		previous = time;
	}

	public KeyUpdate Update(double time, Vec cursor, int userHeldMask = 0, KeysOnlyJudgements? judgements = null)
	{
		if (!double.IsFinite(time) || !cursor.IsFinite || time < previous)
		{
			throw new ArgumentException("Invalid or rewound keys-only sample.");
		}
		previous = time;
		double rate = ModRules.Rate(_003Cplan_003EP.Mods);
		accuracy?.Feedback(judgements);
		Vec? vec = previousCursor;
		Vec? obj;
		if (vec.HasValue)
		{
			Vec valueOrDefault = vec.GetValueOrDefault();
			if (time > cursorTime && time - cursorTime <= 40.0 * rate)
			{
				obj = (cursor - valueOrDefault) / (time - cursorTime);
				goto IL_00ef;
			}
		}
		obj = null;
		goto IL_00ef;
		IL_00ef:
		Vec? vec2 = obj;
		previousCursor = cursor;
		cursorTime = time;
		List<KeyDispatch> list = new List<KeyDispatch>();
		List<SkippedKey> list2 = new List<SkippedKey>(suspendedSkips);
		suspendedSkips.Clear();
		for (int i = 0; i < 2; i++)
		{
			Hold hold = held[i];
			if ((object)hold != null && hold.End <= time)
			{
				list.Add(new KeyDispatch(hold.Owner.Target.Object.Index, i, Down: false, time, "scheduled release"));
				held[i] = null;
				released[i] = time;
			}
		}
		KeysOnlyJitter jitter = _003Cplan_003EP.Jitter;
		double num = (((object)jitter != null && jitter.MayPressEarly) ? ((jitter.EarlyLimit + 40.0) * rate) : 0.0);
		while (next < _003Cplan_003EP.Targets.Count && _003Cplan_003EP.Targets[next].Object.Start - num <= time)
		{
			active.Add(new Pending(_003Cplan_003EP.Targets[next++]));
		}
		foreach (Pending p2 in active)
		{
			HitObject @object = p2.Target.Object;
			if (@object.Kind == ObjectKind.Spinner && _003Cplan_003EP.Mods.HasFlag(Mods.SO))
			{
				p2.HeadDone = true;
				p2.RecoveryUsed = true;
				continue;
			}
			double fallbackMs = _003Cplan_003EP.FallbackMsReal;
			if (fallbackMs > 0.0)
			{
				// 兜底时刻在 [下限, 上限] 内按音符各自抽一次，避免每颗都精确同一毫秒
				double fallbackMax = (_003Cplan_003EP.FallbackMaxMsReal > fallbackMs) ? _003Cplan_003EP.FallbackMaxMsReal : fallbackMs;
				if (fallbackMax > fallbackMs)
				{
					var fallbackRandom = new Random(_003Cplan_003EP.FallbackSeed ^ (@object.Index * 397));
					fallbackMs = fallbackMs + fallbackRandom.NextDouble() * (fallbackMax - fallbackMs);
				}
			}
			double fallbackAt = ((fallbackMs > 0.0 && @object.Kind != ObjectKind.Spinner) ? (@object.Start + fallbackMs * rate) : double.NegativeInfinity);
			bool fallbackDue = fallbackMs > 0.0 && !p2.HeadDone && @object.Kind != ObjectKind.Spinner && time >= fallbackAt && time <= fallbackAt + 250.0 * rate;
			if (@object.Kind != ObjectKind.Spinner && !p2.HeadDone && time >= Math.Max(p2.Target.HeadDeadline, fallbackAt))
			{
				FinishDelay(p2, time, sent: false, "head expired while waiting");
				p2.HeadDone = true;
				if (@object.Kind == ObjectKind.Circle)
				{
					accuracy?.Predicted(@object, 0);
				}
				list2.Add(new SkippedKey(@object.Index, "head window expired"));
			}
			if (held.Any((Hold h) => h?.Owner == p2))
			{
				continue;
			}
			bool flag = (@object.Kind != ObjectKind.Spinner && !p2.HeadDone && (@object.Kind == ObjectKind.Circle || time < @object.End) && Vec.Distance(cursor, @object.Position) <= _003Cplan_003EP.Map.Radius + 1E-07) || fallbackDue;
			bool flag2 = (@object.Kind == ObjectKind.Spinner && !_003Cplan_003EP.ManualSpinner && !p2.RecoveryUsed && time < @object.End) || (@object.Kind == ObjectKind.Slider && p2.HeadDone && !p2.RecoveryUsed && (time >= p2.Target.HeadDeadline || p2.Restoring) && time < @object.End && Vec.Distance(cursor, @object.PositionAt(time)) <= _003Cplan_003EP.Map.Radius * 2.4 + 1E-07);
			if (!flag && !flag2)
			{
				continue;
			}
			string reason = (fallbackDue ? "迟到最后按下时间兜底" : "target timing reached");
			bool flag3 = @object.Kind == ObjectKind.Circle && @object.Start >= _003Cplan_003EP.Map.Duration - 1E-06;
			double? delayDue = p2.DelayDue;
			if (!delayDue.HasValue && flag && @object.Kind == ObjectKind.Circle && accuracy != null)
			{
				Pending pending = p2;
				if ((object)pending.Timing == null)
				{
					pending.Timing = accuracy.Choose(@object);
				}
				if (!accuracy.FeedbackAvailable)
				{
					p2.Timing = new KeysOnlyTiming(@object.Index, 300, 0.0);
					reason = "client feedback unavailable; prioritize hit";
				}
				double num2 = @object.Start + p2.Timing.DelaySongMs;
				if (time < num2)
				{
					double num3 = Math.Min(num2 - time, 20.0 * rate);
					int num4;
					if (!(Vec.Distance(cursor, @object.Position) > _003Cplan_003EP.Map.Radius * 0.8))
					{
						if (vec2.HasValue)
						{
							Vec valueOrDefault2 = vec2.GetValueOrDefault();
							num4 = ((Vec.Distance(cursor + valueOrDefault2 * num3, @object.Position) > _003Cplan_003EP.Map.Radius * 0.9) ? 1 : 0);
						}
						else
						{
							num4 = 0;
						}
					}
					else
					{
						num4 = 1;
					}
					bool flag4 = (byte)num4 != 0;
					bool flag5 = nextHead[@object.Index] <= time + 10.0 * rate;
					if (!flag4 && !flag5)
					{
						continue;
					}
					reason = (flag4 ? "cursor leaving; prioritize hit" : "adjacent head; prioritize hit");
				}
			}
			KeysOnlyJitter jitter2 = _003Cplan_003EP.Jitter;
			if ((object)jitter2 != null)
			{
				delayDue = p2.DelayDue;
				if (!delayDue.HasValue)
				{
					p2.DelayReady = time;
					p2.DelayHead = flag;
					var (num5, flag6) = KeysOnlyJitter.Draw(jitterRandom, jitter2, flag);
					p2.DelaySample = (flag3 ? 0.0 : num5);
					double num6 = Math.Max(p2.DelayReady, @object.Start);
					p2.DelayDue = (flag3 ? num6 : ((flag6 && flag) ? (@object.Start - p2.DelaySample * rate) : (num6 + p2.DelaySample * rate)));
					jitterDraws++;
				}
				if (time < p2.DelayDue.Value)
				{
					continue;
				}
			}
			int num7 = _003Cplan_003EP.KeyUsage.ForcedSide();
			int num8 = ((num7 >= 0) ? num7 : (1 - lastSide));
			if (num7 < 0 && !Ready(num8))
			{
				num8 = 1 - num8;
			}
			if (!Ready(num8))
			{
				if (num7 >= 0 && !Occupied(num8))
				{
					continue;
				}
				if (!p2.ConflictReported)
				{
					list2.Add(new SkippedKey(@object.Index, (num7 >= 0) ? "该击打键仍被占用" : "both keys occupied or release gap"));
					p2.ConflictReported = true;
				}
				if (flag)
				{
					FinishDelay(p2, time, sent: false, "keys occupied after delay");
				}
				if (flag)
				{
					p2.HeadDone = true;
					if (@object.Kind == ObjectKind.Circle)
					{
						accuracy?.Predicted(@object, 0);
					}
				}
				continue;
			}
			FinishDelay(p2, time, sent: true, "sent after strict delay");
			if (flag3)
			{
				TailNoteStart = @object.Start;
				TailNotePress = time;
			}
			p2.HeadDone = true;
			p2.RecoveryUsed = true;
			lastSide = num8;
			if (flag)
			{
				accuracy?.Hit(@object, p2.Timing, time, reason);
			}
			ObjectKind kind = @object.Kind;
			double num9;
			if (kind != 0)
			{
				if (kind == ObjectKind.Slider)
				{
					KeysOnlyTailLift tailLift = _003Cplan_003EP.TailLift;
					if ((object)tailLift != null)
					{
						num9 = SliderRelease(@object, time, tailLift, rate);
						goto IL_09d1;
					}
				}
				num9 = @object.End;
			}
			else
			{
				num9 = time + (_003Cplan_003EP.Hold?.Sample(holdRandom) ?? _003Cplan_003EP.TapHoldMsReal) * rate;
			}
			goto IL_09d1;
			IL_09d1:
			double end = num9;
			held[num8] = new Hold(p2, num8, end);
			list.Add(new KeyDispatch(@object.Index, num8, Down: true, time, fallbackDue ? "迟到最后按下时间兜底" : ((flag ? "cursor entered head" : ((@object.Kind == ObjectKind.Spinner) ? "spinner hold" : "slider recovery")))));
			break;
		}
		foreach (Pending item in active.Where(delegate(Pending p)
		{
			double? delayDue2 = p.DelayDue;
			return delayDue2.HasValue && p.Target.Object.End <= time && p.Target.Object.Kind != ObjectKind.Circle;
		}))
		{
			FinishDelay(item, time, sent: false, "sustain expired while waiting");
			list2.Add(new SkippedKey(item.Target.Object.Index, "sustain ended during strict random delay"));
		}
		active.RemoveAll(delegate(Pending p)
		{
			Pending p3 = p;
			if (p3.Target.Object.Kind != 0)
			{
				if (!(p3.Target.Object.End <= time))
				{
					if (p3.Target.Object.Kind == ObjectKind.Spinner)
					{
						return _003Cplan_003EP.Mods.HasFlag(Mods.SO);
					}
					return false;
				}
				return true;
			}
			return p3.HeadDone && !held.Any((Hold h) => h?.Owner == p3);
		});
		return new KeyUpdate((((object)held[0] != null) ? 1 : 0) | (((object)held[1] != null) ? 2 : 0), list, list2);
		bool Occupied(int s)
		{
			if ((object)held[s] == null)
			{
				return (userHeldMask & (1 << s)) != 0;
			}
			return true;
		}
		bool Ready(int s)
		{
			if (!Occupied(s))
			{
				return time - released[s] >= _003Cplan_003EP.ReleaseGapMsReal * rate;
			}
			return false;
		}
	}
}
