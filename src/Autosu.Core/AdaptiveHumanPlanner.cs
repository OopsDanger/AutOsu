using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

public static class AdaptiveHumanPlanner
{
	public static HumanProfile Ability(Beatmap map, Mods mods, double? stars, out AbilityAdaptation adaptation)
	{
		if (!stars.HasValue)
		{
			goto IL_00e1;
		}
		double valueOrDefault = stars.GetValueOrDefault();
		(double, double, double) tuple;
		if (!(valueOrDefault <= 3.0))
		{
			if (!(valueOrDefault <= 5.0))
			{
				if (!(valueOrDefault <= 6.0))
				{
					if (!(valueOrDefault > 6.0))
					{
						goto IL_00e1;
					}
					tuple = (8000.0, 250000.0, 30000000.0);
				}
				else
				{
					tuple = (6000.0, 150000.0, 12000000.0);
				}
			}
			else
			{
				tuple = (4000.0, 60000.0, 3000000.0);
			}
		}
		else
		{
			tuple = (2200.0, 18000.0, 600000.0);
		}
		goto IL_0103;
		IL_0581:
		object obj;
		int naturalSliders;
		((HumanProfile)obj).NaturalSliders = (byte)naturalSliders != 0;
		((HumanProfile)obj).SharedStyle = true;
		((HumanProfile)obj).AdaptiveMotion = true;
		((HumanProfile)obj).MaxSpeed = adaptation.Speed;
		((HumanProfile)obj).MaxAcceleration = adaptation.Acceleration;
		((HumanProfile)obj).MaxJerk = adaptation.Jerk;
		SharedStyleData data;
		((HumanProfile)obj).DwellMs = data.DwellMs;
		((HumanProfile)obj).TapHoldMs = data.TapHoldMs;
		((HumanProfile)obj).TimingBiasMs = data.TimingBiasMs;
		((HumanProfile)obj).TimingSdMs = data.TimingSdMs;
		((HumanProfile)obj).AimOffsetFraction = data.AimOffsetFraction;
		((HumanProfile)obj).Curvature = data.Curvature;
		((HumanProfile)obj).Alternation = data.Alternation;
		((HumanProfile)obj).Sources = Array.Empty<ReplaySource>();
		((HumanProfile)obj).SpinnerGestures = Array.Empty<SpinnerGesture>();
		return (HumanProfile)obj;
		IL_0103:
		(double, double, double) tuple2 = tuple;
		double num = ModRules.Rate(mods);
		List<double> list = new List<double>();
		List<double> list2 = new List<double>();
		List<double> list3 = new List<double>();
		for (int i = 1; i < map.Objects.Count; i++)
		{
			HitObject hitObject = map.Objects[i - 1];
			HitObject hitObject2 = map.Objects[i];
			double num2 = Math.Max(0.04, (hitObject2.Start - ((hitObject.Kind == ObjectKind.Circle) ? hitObject.Start : ClientRules.SliderTail(map, hitObject))) / 1000.0 / num * 0.8);
			double num3 = Vec.Distance(hitObject.PositionAt(hitObject.End), hitObject2.Position);
			list.Add(1.875 * num3 / num2);
			list2.Add(5.774 * num3 / (num2 * num2));
			list3.Add(60.0 * num3 / Math.Pow(num2, 3.0));
		}
		foreach (HitObject item in map.Objects.Where((HitObject o) => o.Kind == ObjectKind.Slider && o.SpanDuration > 0.0))
		{
			double num4 = (item.Path?.Length ?? 0.0) / (item.SpanDuration / 1000.0 / num);
			list.Add(num4 * 1.4);
			list2.Add(num4 * num4 / Math.Max(map.Radius, 10.0) * 2.0);
			list3.Add(num4 * num4 * num4 / Math.Pow(Math.Max(map.Radius, 10.0), 2.0) * 4.0);
		}
		if (map.Objects.Any((HitObject o) => o.Kind == ObjectKind.Spinner) && !mods.HasFlag(Mods.SO))
		{
			double num5 = Math.PI * 13.0;
			double num6 = SharedHumanStyle.Data.Contours.Max((double[] c) => c.Max());
			list.Add(num5 * num6 * 1.25);
			list2.Add(num5 * num5 * num6 * 1.5);
			list3.Add(num5 * num5 * num5 * num6 * 2.0);
			tuple2 = (Math.Max(tuple2.Item1, num5 * num6 * 1.25), Math.Max(tuple2.Item2, num5 * num5 * num6 * 1.5), Math.Max(tuple2.Item3, num5 * num5 * num5 * num6 * 2.0));
		}
		double num7 = Math.Max(tuple2.Item1, Statistics.Percentile(list, 0.95) * 1.25);
		double num8 = Math.Max(tuple2.Item2, Statistics.Percentile(list2, 0.95) * 1.25);
		double num9 = Math.Max(tuple2.Item3, Statistics.Percentile(list3, 0.95) * 1.25);
		adaptation = new AbilityAdaptation(stars, stars.HasValue ? "original-stars-and-local-real-time-demand" : "unknown-stars-local-real-time-demand", Math.Min(10000.0, num7), Math.Min(400000.0, num8), Math.Min(60000000.0, num9), num7 > 10000.0 || num8 > 400000.0 || num9 > 60000000.0);
		data = SharedHumanStyle.Data;
		obj = new HumanProfile
		{
			Name = "共享人手风格",
			Evidence = "Shared movement style with adaptive engineering ability budgets"
		};
		if (stars.HasValue)
		{
			valueOrDefault = stars.GetValueOrDefault();
			if (valueOrDefault >= 0.0)
			{
				naturalSliders = ((valueOrDefault <= 6.0) ? 1 : 0);
				goto IL_0581;
			}
		}
		naturalSliders = 0;
		goto IL_0581;
		IL_00e1:
		tuple = (2200.0, 18000.0, 600000.0);
		goto IL_0103;
	}

	public static PlayPlan Build(Beatmap map, Mods mods, double target, CancellationToken cancellation = default(CancellationToken), double? stars = null, HitKeyUsage keyUsage = HitKeyUsage.Alternate)
	{
		Beatmap map2 = map;
		keyUsage.Validate();
		bool flag = !double.IsFinite(target);
		if (!flag)
		{
			bool flag2 = ((target < 0.0 || target > 100.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("Invalid accuracy target.");
		}
		AbilityAdaptation adaptation;
		HumanProfile humanProfile = Ability(map2, mods, stars, out adaptation);
		PlayPlan playPlan = HumanPlanner.Build(map2, mods, humanProfile, 100.0, cancellation, keyUsage);
		if (target == 100.0)
		{
			return playPlan with
			{
				Adaptation = adaptation
			};
		}
		PlannedKeyInterval[] array = playPlan.KeyIntervals.ToArray();
		double rate = ModRules.Rate(mods);
		double num = target / 100.0 * playPlan.AccuracyDetails.MaximumPoints;
		double num2 = playPlan.AccuracyDetails.Points;
		Random random = new Random(humanProfile.Seed ^ 0x41434355);
		(PlannedKeyInterval, int, double)[] array2 = (from x in array.Select((PlannedKeyInterval k, int i) => (k: k, i: i, priority: random.NextDouble()))
			where x.k.Kind == ObjectKind.Circle || (x.k.Kind == ObjectKind.Slider && ClientRules.SliderHeadAccuracy(map2, mods))
			orderby x.priority
			select x).ToArray();
		for (int n = 0; n < array2.Length; n++)
		{
			(PlannedKeyInterval, int, double) tuple = array2[n];
			cancellation.ThrowIfCancellationRequested();
			if (Math.Abs(num2 - num) <= 100.0)
			{
				break;
			}
			int l = tuple.Item2;
			PlannedKeyInterval m = array[l];
			HitObject hitObject = map2.Objects[m.ObjectIndex];
			if (playPlan.AccuracyDetails.Objects[hitObject.Index].Value != 300 || Math.Abs(num2 - 200.0 - num) >= Math.Abs(num2 - num))
			{
				continue;
			}
			double num3 = ClientRules.Window(map2, 300) + 10.0 * rate;
			double num4 = ClientRules.Window(map2, 100) - 10.0 * rate;
			if (num4 <= num3)
			{
				continue;
			}
			double? num5 = null;
			int[] array3 = new int[2] { 1, -1 };
			foreach (int num7 in array3)
			{
				for (double num8 = num3; num8 <= num4; num8 += rate)
				{
					double t = hitObject.Start + (double)num7 * num8;
					if (t < playPlan.PerceivedTimes[hitObject.Index] || (l > 0 && t <= array[l - 1].Start + 2.0 * rate) || (l + 1 < array.Length && t >= array[l + 1].Start - 2.0 * rate))
					{
						continue;
					}
					bool flag3 = true;
					for (double num9 = 0.0; num9 <= 20.0 * rate; num9 += 4.0 * rate)
					{
						if (Vec.Distance(playPlan.At(t + num9).Position, hitObject.Position) > map2.Radius * 0.85)
						{
							flag3 = false;
							break;
						}
					}
					if (flag3 && !array.Where((PlannedKeyInterval _, int j) => j != l).Any((PlannedKeyInterval other) => other.Side == m.Side && other.Start < t + 10.0 * rate && other.End > t - 10.0 * rate))
					{
						double num10 = ((m.Kind == ObjectKind.Circle) ? (t + Math.Min(20.0 * rate, m.End - m.Start)) : m.End);
						PlannedKeyInterval plannedKeyInterval = array.Skip(l + 1).FirstOrDefault((PlannedKeyInterval other) => other.Side == m.Side);
						if ((object)plannedKeyInterval != null)
						{
							num10 = Math.Min(num10, plannedKeyInterval.Start - 10.0 * rate);
						}
						if (!(num10 < t + 12.0 * rate))
						{
							array[l] = m with
							{
								Start = t,
								End = num10
							};
							num5 = t;
							break;
						}
					}
				}
				if (num5.HasValue)
				{
					break;
				}
			}
			if (num5.HasValue)
			{
				num2 -= 200.0;
			}
		}
		PlannedFrame[] array4 = playPlan.Frames.Select((PlannedFrame f) => f with
		{
			Keys = 0
		}).ToArray();
		(double Time, int Side, bool Down)[] array5 = (from e in array.SelectMany((PlannedKeyInterval k) => new(double Time, int Side, bool Down)[2]
			{
				(k.Start, 1 << k.Side, true),
				(k.End, 1 << k.Side, false)
			})
			orderby e.Time, e.Down
			select e).ToArray();
		int num11 = 0;
		int num12 = 0;
		for (int num13 = 0; num13 < array4.Length; num13++)
		{
			while (num11 < array5.Length && array5[num11].Item1 <= array4[num13].Time)
			{
				(double Time, int Side, bool Down) tuple2 = array5[num11++];
				num12 = (tuple2.Item3 ? (num12 | tuple2.Item2) : (num12 & ~tuple2.Item2));
			}
			array4[num13] = array4[num13]with
			{
				Keys = num12
			};
		}
		AccuracyEstimate estimate = JudgementEstimator.Evaluate(map2, mods, array4, array, null, cancellation);
		PlannedHit[] hits = array.Select((PlannedKeyInterval k) => new PlannedHit(k.ObjectIndex, k.Start, k.Side, estimate.Objects[k.ObjectIndex].Value, estimate.Objects[k.ObjectIndex].AimConflict)).ToArray();
		return playPlan with
		{
			TargetAccuracy = target,
			EstimatedAccuracy = estimate.Accuracy,
			NearestDiscreteAccuracy = HumanPlanner.NearestAccuracy(map2.Objects.Count, target),
			KeyIntervals = array,
			Frames = array4,
			Hits = hits,
			AccuracyDetails = estimate,
			SliderStrategies = playPlan.SliderStrategies.Select((SliderStrategyDiagnostic d) => d with
			{
				ComponentsLost = estimate.Objects[d.ObjectIndex].ComponentsTotal - estimate.Objects[d.ObjectIndex].ComponentsHit
			}).ToArray(),
			Adaptation = adaptation,
			AdditionalLimits = ((Math.Abs(estimate.Accuracy - target) > 2.0) ? (from o in estimate.Objects
				where o.Value < 300
				select $"object:{o.ObjectIndex}:{o.Reason}").Append("natural-motion-timing-opportunities-limited").ToArray() : Array.Empty<string>())
		};
	}
}
