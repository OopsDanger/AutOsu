using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

internal static class JudgementEstimator
{
	public static AccuracyEstimate Evaluate(Beatmap map, Mods mods, IReadOnlyList<PlannedFrame> frames, IReadOnlyList<PlannedKeyInterval> intervals, Func<double, Vec>? exactPosition = null, CancellationToken cancellation = default(CancellationToken))
	{
		Func<double, Vec> exactPosition2 = exactPosition;
		IReadOnlyList<PlannedFrame> frames2 = frames;
		IReadOnlyList<PlannedKeyInterval> intervals2 = intervals;
		Beatmap map2 = map;
		SliderTickPlan.Validate(map2, cancellation);
		Dictionary<int, PlannedKeyInterval> dictionary = intervals2.ToDictionary((PlannedKeyInterval k) => k.ObjectIndex);
		List<ObjectEstimate> list = new List<ObjectEstimate>();
		double num = double.NegativeInfinity;
		foreach (HitObject @object in map2.Objects)
		{
			HitObject o2 = @object;
			cancellation.ThrowIfCancellationRequested();
			dictionary.TryGetValue(o2.Index, out var key);
			double num2 = key?.Start ?? o2.Start;
			double num3 = Math.Abs(num2 - o2.Start);
			bool flag = o2.Kind != ObjectKind.Spinner && Vec.Distance(Position(num2), o2.Position) > map2.Radius;
			bool flag2 = (object)key != null && intervals2.Any((PlannedKeyInterval k) => k.Side == key.Side && k.Start < key.Start && k.End > key.Start);
			bool flag3 = (object)key != null && !flag && !flag2 && num2 >= num && num3 < ClientRules.Window(map2, 50);
			int num4 = 0;
			int num5 = 0;
			bool? tailHit = null;
			double? measuredTurns = null;
			double? requiredTurns = null;
			int num6 = (flag3 ? ClientRules.Timing(num3, map2) : 0);
			int num7 = (flag3 ? 1 : 0);
			int num8 = 1;
			string reason = (flag2 ? "finger overlap" : ((num2 < num) ? "approximate notelock" : (flag ? "aim outside head" : "timing")));
			if (map2.Client != GameClientKind.Lazer && o2.Kind == ObjectKind.Circle && num6 == 0)
			{
				num = Math.Max(num, o2.Start + ClientRules.Window(map2, 50));
			}
			double num9 = ClientRules.MaximumAccuracyPoints(map2, o2);
			if (o2.Kind == ObjectKind.Slider)
			{
				if (o2.Path != null && o2.End > o2.Start)
				{
					SliderTickPlan sliderTickPlan = SliderTickPlan.For(map2, o2);
					double spacing = sliderTickPlan.Spacing;
					for (int i = 0; i < o2.Spans; i++)
					{
						for (int j = 1; j <= sliderTickPlan.TicksPerSpan; j++)
						{
							if ((j & 0xFF) == 1)
							{
								cancellation.ThrowIfCancellationRequested();
							}
							double num10 = (double)j * spacing;
							num8++;
							if (Follow(o2.Start + (double)i * o2.SpanDuration + num10))
							{
								num7++;
							}
							else
							{
								num4++;
							}
						}
						if (i + 1 < o2.Spans)
						{
							num8++;
							if (Follow(o2.Start + (double)(i + 1) * o2.SpanDuration))
							{
								num7++;
							}
							else
							{
								num5++;
							}
						}
					}
					double at2 = ClientRules.SliderTail(map2, o2);
					num8++;
					tailHit = Follow(at2);
					if (tailHit.Value)
					{
						num7++;
					}
				}
				num6 = ((num7 == num8) ? 300 : ((num7 * 2 >= num8) ? 100 : ((num7 > 0) ? 50 : 0)));
				if (ClientRules.SliderHeadAccuracy(map2, mods))
				{
					num6 = Math.Min(num6, flag3 ? ClientRules.Timing(num3, map2) : 0);
				}
				reason = "approximate slider head/ticks/repeats/tail";
			}
			if (o2.Kind == ObjectKind.Spinner)
			{
				if (mods.HasFlag(Mods.SO))
				{
					num6 = 300;
					num7 = (num8 = 1);
					reason = "official SO";
				}
				else
				{
					PlannedFrame[] array = frames2.Where((PlannedFrame f) => f.Time >= o2.Start && f.Time <= o2.End).ToArray();
					double num11 = 0.0;
					for (int l = 1; l < array.Length; l++)
					{
						if (Held(array[l].Time))
						{
							Vec vec = array[l - 1].Position - new Vec(256.0, 192.0);
							Vec vec2 = array[l].Position - new Vec(256.0, 192.0);
							if (!(Math.Min(vec.Length, vec2.Length) < 20.0))
							{
								num11 += Math.IEEERemainder(Math.Atan2(vec2.Y, vec2.X) - Math.Atan2(vec.Y, vec.X), Math.PI * 2.0) / (Math.PI * 2.0);
							}
						}
					}
					double num12 = Math.Floor(2.0 * ((o2.End - o2.Start) / 1000.0 * ((map2.OD < 5.0) ? (1.5 + 0.2 * map2.OD) : (1.25 + 0.25 * map2.OD)) + 0.5)) / 2.0;
					num11 = Math.Abs(num11);
					num6 = ((num11 >= num12) ? 300 : ((num11 >= Math.Max(0.0, num12 - 1.0) && num11 > 0.0) ? 100 : ((num11 >= num12 * 0.25 && num11 > 0.0) ? 50 : 0)));
					measuredTurns = num11;
					requiredTurns = num12;
					num7 = (int)Math.Floor(num11 * 2.0);
					num8 = (int)Math.Ceiling(num12 * 2.0);
					reason = "geometric-turn approximation; stable velocity gauge is not reproduced";
				}
			}
			double num13 = 300.0;
			double value = num6;
			if (map2.Client == GameClientKind.Lazer && o2.Kind == ObjectKind.Slider)
			{
				num6 = (flag3 ? ClientRules.Timing(num3, map2) : 0);
				num13 = num9;
				value = (double)num6 + Math.Max(0.0, num13 - 450.0 - (double)(30 * (num4 + num5))) + (double)(tailHit.GetValueOrDefault() ? 150 : 0);
				reason = "lazer head timing plus approximate 30-point ticks/repeats and 150-point tail";
			}
			list.Add(new ObjectEstimate(o2.Index, num6, flag, num7, num8, reason)
			{
				AccuracyPoints = ((map2.Client == GameClientKind.Lazer) ? new double?(value) : null),
				MaximumAccuracyPoints = num13,
				HeadHit = ((o2.Kind == ObjectKind.Spinner) ? null : new bool?(flag3)),
				TickMisses = num4,
				RepeatMisses = num5,
				TailHit = tailHit,
				MeasuredTurns = measuredTurns,
				RequiredTurns = requiredTurns
			});
			bool Follow(double at)
			{
				if (Held(at))
				{
					return Vec.Distance(Position(at), o2.PositionAt(at)) <= map2.Radius * 2.4;
				}
				return false;
			}
		}
		List<string> list2 = new List<string> { "Stable hit-error rounding and notelock are approximated; transport latency is not included." };
		if (map2.Objects.Any((HitObject o) => o.Kind == ObjectKind.Slider))
		{
			list2.Add("Slider tick generation/follow hysteresis and legacy SV quirks are approximated.");
		}
		if (map2.Objects.Any((HitObject o) => o.Kind == ObjectKind.Spinner) && !mods.HasFlag(Mods.SO))
		{
			list2.Add("Spinner scoring uses geometric held turns, not the stable velocity/gauge algorithm.");
		}
		if (map2.Client != GameClientKind.Lazer && mods.HasFlag(Mods.ScoreV2))
		{
			list2.Add("ScoreV2 head limiting is approximated; full stable ScoreV2 processing is not reproduced.");
		}
		if (map2.Client == GameClientKind.Lazer)
		{
			list2.Add("Lazer component weighting is included; tick generation, follow hysteresis and spinner processing still require client verification.");
		}
		return new AccuracyEstimate(list, list2.ToArray());
		bool Held(double time)
		{
			return intervals2.Any((PlannedKeyInterval k) => k.Start <= time && k.End > time);
		}
		Vec Position(double time)
		{
			if (exactPosition2 != null)
			{
				return exactPosition2(time);
			}
			int num14 = 0;
			int num15 = frames2.Count - 1;
			while (num14 < num15)
			{
				int num16 = (num14 + num15 + 1) / 2;
				if (frames2[num16].Time <= time)
				{
					num14 = num16;
				}
				else
				{
					num15 = num16 - 1;
				}
			}
			if (num14 + 1 >= frames2.Count)
			{
				return frames2[num14].Position;
			}
			PlannedFrame plannedFrame = frames2[num14];
			PlannedFrame plannedFrame2 = frames2[num14 + 1];
			return Vec.Lerp(plannedFrame.Position, plannedFrame2.Position, Math.Clamp((time - plannedFrame.Time) / (plannedFrame2.Time - plannedFrame.Time), 0.0, 1.0));
		}
	}
}
