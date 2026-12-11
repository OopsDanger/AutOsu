using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

public static class MechanicalPlanner
{
	public static Vec Position(Beatmap map, Mods mods, double time)
	{
		int num = 0;
		int num2 = map.Objects.Count - 1;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (map.Objects[num3].Start <= time)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		HitObject hitObject = map.Objects[num];
		if (time < hitObject.Start)
		{
			return hitObject.Position;
		}
		if (hitObject.Kind == ObjectKind.Spinner && !mods.HasFlag(Mods.SO))
		{
			double num4 = Math.Max(0.0, Math.Min(time, hitObject.End) - hitObject.Start) / 1000.0 / ModRules.Rate(mods) * (Math.PI * 2.0) * 7.5;
			return new Vec(256.0, 192.0) + new Vec(Math.Cos(num4), Math.Sin(num4)) * 80.0;
		}
		return hitObject.PositionAt(Math.Min(time, hitObject.End));
	}

	public static PlayPlan Build(Beatmap map, Mods mods, HumanProfile profile, CancellationToken cancellation = default(CancellationToken), HitKeyUsage keyUsage = HitKeyUsage.Alternate)
	{
		Beatmap map2 = map;
		keyUsage.Validate();
		SliderTickPlan.Validate(map2, cancellation);
		mods = ModRules.Normalize(mods);
		if (map2.Objects.Count == 0)
		{
			throw new ArgumentException("Empty beatmap.");
		}
		double rate = ModRules.Rate(mods);
		List<PlannedKeyInterval> keys = new List<PlannedKeyInterval>();
		List<string> list = new List<string>();
		int num = 1;
		foreach (HitObject @object in map2.Objects)
		{
			HitObject o2 = @object;
			cancellation.ThrowIfCancellationRequested();
			if (o2.Kind == ObjectKind.Spinner && mods.HasFlag(Mods.SO))
			{
				continue;
			}
			int num2 = keyUsage.ForcedSide();
			int num3 = ((num2 >= 0) ? num2 : (1 - num));
			if (num2 < 0 && !Free(num3))
			{
				num3 = 1 - num3;
			}
			if (!Free(num3))
			{
				list.Add($"object:{o2.Index}:both-fingers-held");
				continue;
			}
			double num4 = ((o2.Kind == ObjectKind.Circle) ? (o2.Start + 20.0 * rate) : Math.Max(o2.Start + 0.5 * rate, o2.End));
			HitObject hitObject = map2.Objects.Skip(o2.Index + 1).FirstOrDefault();
			if (o2.Kind == ObjectKind.Circle && hitObject != null)
			{
				num4 = Math.Min(num4, Math.Max(o2.Start + 0.5 * rate, hitObject.Start - 0.5 * rate));
			}
			keys.Add(new PlannedKeyInterval(o2.Index, o2.Kind, o2.Start, num4, num3));
			num = num3;
			if (o2.Kind != 0 && hitObject != null && hitObject.Start < o2.End && Vec.Distance(o2.PositionAt(hitObject.Start), hitObject.Position) > map2.Radius)
			{
				list.Add($"object:{o2.Index}:overlapping-spatial-demands:{hitObject.Index}");
			}
			bool Free(int s)
			{
				return !keys.Any((PlannedKeyInterval k) => k.Side == s && k.End > o2.Start - 0.5 * rate);
			}
		}
		double num5 = Math.Min(0.0, map2.Objects[0].Start - map2.PreemptMs);
		double num6 = map2.Duration + 500.0 * rate;
		if ((num6 - num5) / 4.0 > 2000000.0)
		{
			throw new NotSupportedException("Beatmap exceeds planning capacity.");
		}
		List<PlannedFrame> list2 = new List<PlannedFrame>();
		(double Time, int Side, bool Down)[] array = (from e in keys.SelectMany((PlannedKeyInterval k) => new(double Time, int Side, bool Down)[2]
			{
				(k.Start, k.Side, true),
				(k.End, k.Side, false)
			})
			orderby e.Time, e.Down
			select e).ToArray();
		int num7 = 0;
		int num8 = 0;
		for (double num9 = num5; num9 <= num6; num9 += 4.0)
		{
			if ((list2.Count & 0x3FF) == 0)
			{
				cancellation.ThrowIfCancellationRequested();
			}
			while (num7 < array.Length && array[num7].Item1 <= num9)
			{
				(double Time, int Side, bool Down) tuple = array[num7++];
				num8 = (tuple.Item3 ? (num8 | (1 << tuple.Item2)) : (num8 & ~(1 << tuple.Item2)));
			}
			list2.Add(new PlannedFrame(num9, Position(map2, mods, num9), num8));
		}
		AccuracyEstimate estimate = JudgementEstimator.Evaluate(map2, mods, list2, keys, (double t) => Position(map2, mods, t), cancellation);
		PlannedHit[] array2 = keys.Select((PlannedKeyInterval k) => new PlannedHit(k.ObjectIndex, k.Start, k.Side, estimate.Objects[k.ObjectIndex].Value, estimate.Objects[k.ObjectIndex].AimConflict)).ToArray();
		return new PlayPlan(map2, mods, profile, 100.0, estimate.Accuracy, 100.0, array2.Count((PlannedHit h) => h.AimConflict), 0, list2, array2)
		{
			Mode = AimMode.Mechanical,
			TimingScale = 0.0,
			KeyIntervals = keys,
			AccuracyDetails = estimate,
			AdditionalLimits = list,
			PerceivedTimes = map2.Objects.Select((HitObject o) => o.Start - map2.PreemptMs).ToArray(),
			MovementStarts = map2.Objects.Select((HitObject o) => o.Start).ToArray()
		};
	}
}
