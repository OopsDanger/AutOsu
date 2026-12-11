using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

public static class HumanPlanner
{
	private sealed class Action
	{
		public required HitObject Object;

		public double HitTime;

		public double PerceivedTime;

		public double MovementStart;

		public double LeaveTime;

		public Vec Aim;

		public bool StraightSlider;

		public HumanSliderStrategy Strategy;

		public SpinnerMotion? Spinner;

		public SliderMotion? Slider;
	}

	private sealed record KeyInterval(double Start, double End, int Side, int ObjectIndex);

	private static Vec Cap(Vec v, double max)
	{
		if (!(v.Length > max))
		{
			return v;
		}
		return v * (max / v.Length);
	}

	public static PlayPlan Build(Beatmap map, Mods mods, HumanProfile profile, double targetAccuracy, CancellationToken cancellation = default(CancellationToken), HitKeyUsage keyUsage = HitKeyUsage.Alternate)
	{
		Beatmap map2 = map;
		HumanProfile profile2 = profile;
		keyUsage.Validate();
		PlayPlan playPlan = BuildInternal(map2, mods, profile2, targetAccuracy, cancellation, new HashSet<int>(), 0, null, motionOnly: false, keyUsage);
		if (targetAccuracy == 100.0)
		{
			return playPlan with
			{
				TimingCandidates = new _003C_003Ez__ReadOnlySingleElementList<TimingCandidate>(new TimingCandidate(playPlan.TimingScale, playPlan.EstimatedAccuracy, playPlan.AbilityConflicts))
			};
		}
		List<PlayPlan> plans = new List<PlayPlan> { playPlan };
		PlayPlan best = playPlan;
		if (Math.Abs(best.EstimatedAccuracy - targetAccuracy) > 1.25 && profile2.TimingSdMs > 0.0 && map2.Objects.Any((HitObject o) => o.Kind != ObjectKind.Spinner))
		{
			double[] array = new double[4] { 0.85, 1.15, 0.7, 1.3 };
			foreach (double num in array)
			{
				Consider(playPlan.TimingScale * num);
				if (Math.Abs(best.EstimatedAccuracy - targetAccuracy) <= 1.25)
				{
					break;
				}
			}
			if (Math.Abs(best.EstimatedAccuracy - targetAccuracy) > 1.25)
			{
				Consider(0.15);
			}
			for (int j = 0; j < 3; j++)
			{
				if (!(Math.Abs(best.EstimatedAccuracy - targetAccuracy) > 1.25))
				{
					break;
				}
				PlayPlan[] array2 = plans.OrderBy((PlayPlan p) => p.TimingScale).ToArray();
				(PlayPlan, PlayPlan) tuple = (from p in array2.Zip(array2.Skip(1), (PlayPlan a, PlayPlan b) => (a: a, b: b))
					where (p.a.EstimatedAccuracy - targetAccuracy) * (p.b.EstimatedAccuracy - targetAccuracy) <= 0.0
					orderby Math.Min(Math.Abs(p.a.EstimatedAccuracy - targetAccuracy), Math.Abs(p.b.EstimatedAccuracy - targetAccuracy))
					select p).FirstOrDefault();
				if ((object)tuple.Item1 == null)
				{
					break;
				}
				Consider((tuple.Item1.TimingScale + tuple.Item2.TimingScale) * 0.5);
			}
		}
		return best with
		{
			TimingCandidates = plans.Select((PlayPlan p) => new TimingCandidate(p.TimingScale, p.EstimatedAccuracy, p.AbilityConflicts)).ToArray()
		};
		void Consider(double scale)
		{
			scale = Math.Clamp(scale, 0.15, 15.0);
			if (!plans.Any((PlayPlan p) => Math.Abs(p.TimingScale - scale) < 1E-08))
			{
				cancellation.ThrowIfCancellationRequested();
				PlayPlan playPlan2 = BuildInternal(map2, mods, profile2, targetAccuracy, cancellation, new HashSet<int>(), 0, scale, motionOnly: false, keyUsage);
				plans.Add(playPlan2);
				if (Math.Abs(playPlan2.EstimatedAccuracy - targetAccuracy) < Math.Abs(best.EstimatedAccuracy - targetAccuracy) - 1E-09)
				{
					best = playPlan2;
				}
			}
		}
	}

	internal static PlayPlan BuildAtScaleForDiagnostics(Beatmap map, Mods mods, HumanProfile profile, double target, double scale)
	{
		bool flag = !double.IsFinite(scale);
		if (!flag)
		{
			bool flag2 = ((scale < 0.15 || scale > 15.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("Invalid diagnostic scale.");
		}
		return BuildInternal(map, mods, profile, target, CancellationToken.None, new HashSet<int>(), 0, scale);
	}

	internal static PlayPlan BuildMotionOnly(Beatmap map, Mods mods, HumanProfile profile, CancellationToken cancellation)
	{
		return BuildInternal(map, mods, profile, 100.0, cancellation, new HashSet<int>(), 0, null, motionOnly: true);
	}

	private static PlayPlan BuildInternal(Beatmap map, Mods mods, HumanProfile profile, double targetAccuracy, CancellationToken cancellation, HashSet<int> blockedSimplification, int pass, double? forcedScale, bool motionOnly = false, HitKeyUsage keyUsage = HitKeyUsage.Alternate)
	{
		HumanProfile profile2 = profile;
		Beatmap map2 = map;
		SliderTickPlan.Validate(map2, cancellation);
		mods = ModRules.Normalize(mods);
		bool flag = !double.IsFinite(targetAccuracy);
		if (!flag)
		{
			bool flag2 = ((targetAccuracy < 0.0 || targetAccuracy > 100.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentOutOfRangeException("targetAccuracy");
		}
		if (profile2.MaxSpeed <= 0.0 || profile2.MaxAcceleration <= 0.0 || !double.IsFinite(profile2.MaxSpeed + profile2.MaxAcceleration + profile2.MaxJerk) || profile2.MaxJerk <= 0.0)
		{
			throw new ArgumentException("Invalid physical limits.");
		}
		if (map2.Objects.Count == 0)
		{
			throw new ArgumentException("Empty beatmap.");
		}
		flag = !double.IsFinite(profile2.TimingBiasMs + profile2.TimingSdMs + profile2.DwellMs + profile2.Alternation + profile2.AimOffsetFraction + profile2.Curvature + profile2.TapHoldMs + profile2.ReactionDelayMs) || profile2.TimingSdMs < 0.0;
		if (!flag)
		{
			double alternation = profile2.Alternation;
			bool flag2 = ((alternation < 0.0 || alternation > 1.0) ? true : false);
			flag = flag2;
		}
		if (flag || profile2.DwellMs < 0.0 || profile2.TapHoldMs <= 0.0 || profile2.ReactionDelayMs < 0.0)
		{
			throw new ArgumentException("Invalid human profile.");
		}
		double num = forcedScale ?? ((targetAccuracy == 100.0) ? 0.15 : TimingScale(map2, mods, profile2, targetAccuracy));
		double rate = ModRules.Rate(mods);
		Random random = new Random(profile2.Seed);
		List<Action> actions = new List<Action>();
		List<KeyInterval> list = new List<KeyInterval>();
		Random random2 = new Random(profile2.Seed ^ 0x52454143);
		HumanSliderStrategy[] array = HumanSliderPolicy.Select(map2, mods, !motionOnly && profile2.NaturalSliders);
		double num2 = 0.0;
		foreach (HitObject object2 in map2.Objects)
		{
			num2 = 0.35 * num2 + Math.Sqrt(0.8775000000000001) * Gaussian();
			double num3 = (profile2.TimingBiasMs + num2 * profile2.TimingSdMs) * num * rate;
			if (targetAccuracy == 100.0)
			{
				double num4 = Math.Max(0.25, ClientRules.Window(map2, 300) - 10.0 * rate);
				num3 = num4 * 0.65 * Math.Tanh(num3 / Math.Max(1.0, num4 * 0.65));
			}
			double num5 = random.NextDouble() * (Math.PI * 2.0);
			Vec vec = new Vec(Math.Cos(num5), Math.Sin(num5)) * (map2.Radius * profile2.AimOffsetFraction * Math.Clamp(0.5 + Math.Abs(Gaussian()) * 0.5, 0.4, 1.6));
			double num6 = object2.Start - map2.PreemptMs + profile2.ReactionDelayMs * (0.8 + 0.4 * random2.NextDouble()) * rate;
			double val = ((motionOnly || object2.Kind == ObjectKind.Spinner) ? object2.Start : (object2.Start + num3));
			val = Math.Max(val, num6);
			if (!motionOnly && actions.Count > 0)
			{
				List<Action> list2 = actions;
				val = Math.Max(list2[list2.Count - 1].HitTime + 4.0, val);
			}
			bool straightSlider = !motionOnly && pass < 3 && !blockedSimplification.Contains(object2.Index) && object2.Path != null && object2.Path.ChordDeviation() <= map2.Radius * 0.5;
			actions.Add(new Action
			{
				Object = object2,
				HitTime = val,
				PerceivedTime = num6,
				LeaveTime = ((object2.Kind == ObjectKind.Circle) ? (val + profile2.DwellMs * rate) : ((object2.Kind == ObjectKind.Slider) ? (ClientRules.SliderTail(map2, object2) + 2.0 * rate) : (object2.End - 20.0 * rate))),
				Strategy = array[object2.Index],
				Aim = object2.Position + vec,
				StraightSlider = straightSlider
			});
		}
		if (motionOnly)
		{
			foreach (Action item in actions.Where((Action a) => a.Object.Kind != ObjectKind.Circle))
			{
				item.LeaveTime = item.Object.End;
			}
		}
		foreach (Action item2 in actions.Where((Action a) => a.Object.Kind == ObjectKind.Slider))
		{
			if (item2.Strategy == HumanSliderStrategy.HeadOnly)
			{
				item2.LeaveTime = item2.HitTime + 35.0 * rate;
			}
			HumanSliderStrategy strategy = item2.Strategy;
			if ((uint)(strategy - 1) <= 1u)
			{
				item2.StraightSlider = false;
			}
			else if (item2.Object.Path != null && item2.Object.SpanDuration > 0.0)
			{
				item2.Slider = new SliderMotion(item2.Object, item2.Aim, map2.Radius, profile2, rate, item2.StraightSlider, item2.Strategy);
			}
		}
		foreach (Action item3 in actions.Where((Action a) => a.Object.Kind == ObjectKind.Spinner && !mods.HasFlag(Mods.SO)))
		{
			int num7 = actions.IndexOf(item3);
			Vec entry = ((num7 > 0) ? actions[num7 - 1].Object.PositionAt(actions[num7 - 1].Object.End) : new Vec(341.0, 192.0));
			item3.Spinner = new SpinnerMotion(item3.Object, entry, profile2, rate, random);
		}
		double start = Math.Min(0.0, actions[0].HitTime - 1200.0 * rate);
		double num8 = map2.Duration + 500.0 * rate;
		if ((num8 - start) / 4.0 > 2000000.0)
		{
			throw new NotSupportedException("谱面过长，超出当前规划容量。");
		}
		int num9 = 1;
		double[] array2 = new double[2]
		{
			double.NegativeInfinity,
			double.NegativeInfinity
		};
		foreach (Action item4 in from a in actions
			orderby a.HitTime
			select a into _
			where !motionOnly
			select _)
		{
			int num10 = keyUsage.ForcedSide();
			int side = ((num10 >= 0) ? num10 : ((random.NextDouble() < profile2.Alternation) ? (1 - num9) : num9));
			if (num10 < 0 && array2[side] >= item4.HitTime - 10.0 * rate)
			{
				side = 1 - side;
			}
			if (array2[side] >= item4.HitTime - 10.0 * rate)
			{
				int num11 = list.FindLastIndex((KeyInterval k) => k.Side == side);
				if (num11 >= 0)
				{
					list[num11] = list[num11]with
					{
						End = Math.Max(list[num11].Start + 4.0 * rate, item4.HitTime - 12.0 * rate)
					};
				}
			}
			double num12 = ((item4.Object.Kind == ObjectKind.Circle || item4.Strategy == HumanSliderStrategy.HeadOnly) ? (item4.HitTime + ((item4.Strategy == HumanSliderStrategy.HeadOnly) ? 35.0 : Math.Clamp(profile2.TapHoldMs + Gaussian() * 15.0, 35.0, 140.0)) * rate) : Math.Max(item4.HitTime + 20.0 * rate, (item4.Object.Kind == ObjectKind.Slider) ? (ClientRules.SliderTail(map2, item4.Object) + 4.0 * rate) : (item4.Object.End - 20.0 * rate)));
			if (item4.Object.Kind != ObjectKind.Spinner || !mods.HasFlag(Mods.SO))
			{
				list.Add(new KeyInterval(item4.HitTime, num12, side, item4.Object.Index));
				array2[side] = num12;
				num9 = side;
			}
		}
		(double Time, int Side, bool Down)[] array3 = (from e in list.SelectMany((KeyInterval k) => new(double Time, int Side, bool Down)[2]
			{
				(k.Start, k.Side, true),
				(k.End, k.Side, false)
			})
			orderby e.Time, e.Down
			select e).ToArray();
		for (int j = 0; j < actions.Count; j++)
		{
			Action action2 = actions[j];
			Vec vec2 = ((action2.Spinner == null) ? action2.Aim : During(action2, action2.HitTime));
			if (j == 0)
			{
				action2.MovementStart = Math.Max(action2.PerceivedTime, action2.HitTime - TravelMs(new Vec(256.0, 192.0), vec2));
				continue;
			}
			Action action3 = actions[j - 1];
			double num13 = TravelMs(During(action3, action3.LeaveTime), vec2);
			double num14 = ((action3.Object.Kind == ObjectKind.Circle) ? Math.Max(action3.HitTime, Math.Min(action3.LeaveTime, action2.HitTime - num13)) : Math.Max(action3.HitTime, action3.LeaveTime));
			if (targetAccuracy == 100.0 && action3.Object.Kind == ObjectKind.Slider && action3.Strategy != HumanSliderStrategy.HeadOnly)
			{
				double num15 = ClientRules.SliderTail(map2, action3.Object);
				for (double num16 = Math.Max(action3.HitTime + 8.0 * rate, Math.Max(num15 - 120.0 * rate, action2.HitTime - num13)); num16 < num14; num16 += 4.0 * rate)
				{
					double num17 = action2.HitTime - num16;
					if (num17 <= 0.0)
					{
						continue;
					}
					Vec a2 = During(action3, num16);
					bool flag3 = true;
					for (double num18 = num16; num18 <= num15; num18 += 2.0 * rate)
					{
						if (Vec.Distance(Vec.Lerp(a2, vec2, Smooth(Math.Clamp((num18 - num16) / num17, 0.0, 1.0))), action3.Object.PositionAt(num18)) > map2.Radius * 1.4)
						{
							flag3 = false;
							break;
						}
					}
					if (flag3)
					{
						num14 = num16;
						break;
					}
				}
			}
			action2.MovementStart = Math.Max(num14, action2.PerceivedTime);
			if (motionOnly && action2.HitTime < action3.LeaveTime + num13)
			{
				action2.MovementStart = Math.Max(action2.PerceivedTime, Math.Max(action3.HitTime, action2.HitTime - num13));
			}
		}
		Action[] source = actions.Where((Action a) => a.Spinner != null).ToArray();
		List<PlannedFrame> frames = new List<PlannedFrame>();
		MotionLimiter motionLimiter = new MotionLimiter(new Vec(256.0, 192.0), profile2);
		int num19 = 0;
		int num20 = 0;
		double dt = 0.004 / rate;
		Vec vec3 = Desired(start - 4.0, start);
		double time2;
		for (time2 = start; time2 <= num8; time2 += 4.0)
		{
			if ((frames.Count & 0x3FF) == 0)
			{
				cancellation.ThrowIfCancellationRequested();
			}
			Vec vec4 = Desired(time2, time2);
			Vec vec5 = Desired(time2 + 4.0, time2);
			Vec targetVelocity = Cap((vec5 - vec3) / (2.0 * dt), profile2.MaxSpeed);
			Vec targetAcceleration = Cap((vec5 - vec4 * 2.0 + vec3) / (dt * dt), profile2.MaxAcceleration);
			Vec position = motionLimiter.Step(vec4, targetVelocity, targetAcceleration, dt, source.Any((Action a) => time2 >= a.Object.Start - 400.0 * rate && time2 <= a.Object.End + 400.0 * rate));
			while (num19 < array3.Length && array3[num19].Item1 <= time2)
			{
				(double Time, int Side, bool Down) tuple = array3[num19++];
				int num21 = 1 << tuple.Item2;
				num20 = (tuple.Item3 ? (num20 | num21) : (num20 & ~num21));
			}
			frames.Add(new PlannedFrame(time2, position, num20));
			vec3 = vec4;
		}
		if (frames.Count == 0)
		{
			throw new InvalidOperationException("Empty trajectory.");
		}
		List<PlannedFrame> list3 = frames;
		int index = list3.Count - 1;
		List<PlannedFrame> list4 = frames;
		list3[index] = list4[list4.Count - 1]with
		{
			Keys = 0
		};
		if (motionOnly)
		{
			return new PlayPlan(map2, mods, profile2, 100.0, 0.0, 0.0, 0, 0, frames, Array.Empty<PlannedHit>())
			{
				PerceivedTimes = actions.Select((Action a) => a.PerceivedTime).ToArray(),
				MovementStarts = actions.Select((Action a) => a.MovementStart).ToArray()
			};
		}
		bool flag4 = false;
		foreach (Action item5 in actions.Where((Action a) => a.StraightSlider && a.Strategy == HumanSliderStrategy.NaturalFollow))
		{
			HitObject @object = item5.Object;
			int num22 = Math.Clamp((int)Math.Ceiling((@object.Start - start) / 4.0), 0, frames.Count - 1);
			int num23 = Math.Clamp((int)Math.Floor((@object.End - 36.0 * rate - start) / 4.0), num22, frames.Count - 1);
			for (int l = num22; l <= num23; l++)
			{
				if (Vec.Distance(frames[l].Position, @object.PositionAt(frames[l].Time)) > map2.Radius * 2.2)
				{
					blockedSimplification.Add(@object.Index);
					flag4 = true;
					break;
				}
			}
		}
		if (flag4)
		{
			return BuildInternal(map2, mods, profile2, targetAccuracy, cancellation, blockedSimplification, pass + 1, forcedScale, motionOnly, keyUsage);
		}
		PlannedKeyInterval[] array4 = list.Select((KeyInterval k) => new PlannedKeyInterval(k.ObjectIndex, map2.Objects[k.ObjectIndex].Kind, k.Start, k.End, k.Side)).ToArray();
		if (targetAccuracy == 100.0)
		{
			for (int m = 0; m < array4.Length; m++)
			{
				PlannedKeyInterval i = array4[m];
				HitObject hitObject = map2.Objects[i.ObjectIndex];
				if (hitObject.Kind == ObjectKind.Spinner)
				{
					continue;
				}
				double num24 = Math.Max(0.25, ClientRules.Window(map2, 300) - 10.0 * rate);
				double num25 = Math.Max(hitObject.Start - num24, actions[hitObject.Index].PerceivedTime);
				double num26 = hitObject.Start + num24;
				if (m > 0)
				{
					num25 = Math.Max(num25, array4[m - 1].Start + 4.0 * rate);
				}
				if (m + 1 < array4.Length)
				{
					num26 = Math.Min(num26, array4[m + 1].Start - 4.0 * rate);
				}
				PlannedKeyInterval plannedKeyInterval = array4.Take(m).LastOrDefault((PlannedKeyInterval x) => x.Side == i.Side);
				if ((object)plannedKeyInterval != null)
				{
					num25 = Math.Max(num25, plannedKeyInterval.End + 4.0 * rate);
				}
				PlannedKeyInterval plannedKeyInterval2 = array4.Skip(m + 1).FirstOrDefault((PlannedKeyInterval x) => x.Side == i.Side);
				double num27 = i.End - i.Start;
				if ((object)plannedKeyInterval2 != null)
				{
					num26 = Math.Min(num26, plannedKeyInterval2.Start - 4.0 * rate - ((hitObject.Kind == ObjectKind.Circle) ? Math.Min(num27, 35.0 * rate) : 0.0));
				}
				double num28 = i.Start;
				double num29 = double.PositiveInfinity;
				for (double num30 = num25; num30 <= num26; num30 += rate)
				{
					if (!(Vec.Distance(Position(num30), hitObject.Position) > map2.Radius * 0.9))
					{
						double num31 = Math.Abs(num30 - i.Start);
						if (num31 < num29)
						{
							num28 = num30;
							num29 = num31;
						}
					}
				}
				if (double.IsFinite(num29))
				{
					double num32 = ((hitObject.Kind == ObjectKind.Circle) ? (num28 + num27) : i.End);
					if ((object)plannedKeyInterval2 != null)
					{
						num32 = Math.Min(num32, plannedKeyInterval2.Start - 4.0 * rate);
					}
					if (num32 >= num28 + 4.0 * rate)
					{
						array4[m] = i with
						{
							Start = num28,
							End = num32
						};
					}
				}
			}
			(double Time, int Side, bool Down)[] array5 = (from e in array4.SelectMany((PlannedKeyInterval k) => new(double Time, int Side, bool Down)[2]
				{
					(k.Start, 1 << k.Side, true),
					(k.End, 1 << k.Side, false)
				})
				orderby e.Time, e.Down
				select e).ToArray();
			int num33 = 0;
			int num34 = 0;
			for (int n = 0; n < frames.Count; n++)
			{
				while (num33 < array5.Length && array5[num33].Item1 <= frames[n].Time)
				{
					(double Time, int Side, bool Down) tuple2 = array5[num33++];
					num34 = (tuple2.Item3 ? (num34 | tuple2.Item2) : (num34 & ~tuple2.Item2));
				}
				frames[n] = frames[n]with
				{
					Keys = num34
				};
			}
		}
		AccuracyEstimate accuracy = JudgementEstimator.Evaluate(map2, mods, frames, array4, null, cancellation);
		List<PlannedHit> list5 = array4.Select((PlannedKeyInterval k) => new PlannedHit(k.ObjectIndex, k.Start, k.Side, accuracy.Objects[k.ObjectIndex].Value, accuracy.Objects[k.ObjectIndex].AimConflict)).ToList();
		double accuracy2 = accuracy.Accuracy;
		double nearestDiscreteAccuracy = NearestAccuracy(map2.Objects.Count, targetAccuracy);
		SpinnerDiagnostic[] spinnerDiagnostics = source.Select(delegate(Action a)
		{
			MotionPeaks motionPeaks = SpinnerMotion.Measure((from f in frames
				where f.Time >= a.Object.Start - 400.0 * rate && f.Time <= a.Object.End + 400.0 * rate
				select f.Position).ToArray(), dt);
			Vec[] points = (from f in frames
				where f.Time >= a.Object.Start && f.Time <= a.Object.End
				select f.Position).ToArray();
			return a.Spinner.Diagnostic with
			{
				ExecutedPeaks = motionPeaks,
				ExecutedTurnsPerSecond = SpinnerMotion.TurnsPerSecond(points, dt),
				EntryExitWithinLimits = (motionPeaks.Speed <= profile2.MaxSpeed * 1.001 && motionPeaks.Acceleration <= profile2.MaxAcceleration * 1.001 && motionPeaks.Jerk <= profile2.MaxJerk * 1.001)
			};
		}).ToArray();
		return new PlayPlan(map2, mods, profile2, targetAccuracy, accuracy2, nearestDiscreteAccuracy, list5.Count((PlannedHit h) => h.AimConflict), actions.Count((Action a) => a.StraightSlider && a.Strategy == HumanSliderStrategy.NaturalFollow), frames, list5)
		{
			SliderStrategies = actions.Where((Action a) => a.Object.Kind == ObjectKind.Slider).Select(delegate(Action a)
			{
				int index2 = a.Object.Index;
				HumanSliderStrategy strategy2 = a.Strategy;
				return new SliderStrategyDiagnostic(index2, strategy2, a.Strategy switch
				{
					HumanSliderStrategy.HeadOnly => "dense short-slider run; intentional component sacrifice", 
					HumanSliderStrategy.HeadHold => "path stays near the head", 
					HumanSliderStrategy.Smoothed => "radius-scaled small reversal simplification", 
					_ => "natural follow", 
				}, accuracy.Objects[a.Object.Index].ComponentsTotal - accuracy.Objects[a.Object.Index].ComponentsHit);
			}).ToArray(),
			TimingScale = num,
			KeyIntervals = array4,
			AccuracyDetails = accuracy,
			PerceivedTimes = actions.Select((Action a) => a.PerceivedTime).ToArray(),
			MovementStarts = actions.Select((Action a) => a.MovementStart).ToArray(),
			SpinnerDiagnostics = spinnerDiagnostics
		};
		Vec Desired(double time, double knownAt)
		{
			if (time < actions[0].HitTime)
			{
				Action action4 = actions[0];
				if (knownAt < action4.PerceivedTime || time <= action4.MovementStart)
				{
					return new Vec(256.0, 192.0);
				}
				Vec b = ((action4.Spinner == null) ? action4.Aim : During(action4, action4.HitTime));
				return Vec.Lerp(new Vec(256.0, 192.0), b, Smooth(Math.Clamp((time - action4.MovementStart) / Math.Max(4.0, action4.HitTime - action4.MovementStart), 0.0, 1.0)));
			}
			int num36 = 0;
			int num37 = actions.Count - 1;
			while (num36 < num37)
			{
				int num38 = (num36 + num37 + 1) / 2;
				if (actions[num38].HitTime <= time)
				{
					num36 = num38;
				}
				else
				{
					num37 = num38 - 1;
				}
			}
			Action action5 = actions[num36];
			if (num36 + 1 >= actions.Count)
			{
				return During(action5, Math.Min(time, (action5.Object.Kind == ObjectKind.Circle) ? time : action5.Object.End));
			}
			Action action6 = actions[num36 + 1];
			if (knownAt < action6.PerceivedTime)
			{
				return During(action5, time);
			}
			Vec vec6 = ((action6.Spinner == null) ? action6.Aim : During(action6, action6.HitTime));
			double movementStart = action6.MovementStart;
			if (time <= movementStart)
			{
				return During(action5, time);
			}
			double num39 = Math.Max(4.0, action6.HitTime - movementStart);
			double num40 = Math.Clamp((time - movementStart) / num39, 0.0, 1.0);
			Vec vec7 = During(action5, movementStart);
			Vec v = (During(action5, movementStart + 2.0) - During(action5, movementStart - 2.0)) / 4.0 * num39;
			Vec v2 = (During(action5, movementStart + 2.0) - vec7 * 2.0 + During(action5, movementStart - 2.0)) / 4.0 * (num39 * num39);
			Vec v3 = (During(action6, action6.HitTime + 2.0) - During(action6, action6.HitTime - 2.0)) / 4.0 * num39;
			Vec v4 = (During(action6, action6.HitTime + 2.0) - vec6 * 2.0 + During(action6, action6.HitTime - 2.0)) / 4.0 * (num39 * num39);
			double num41 = Math.Max(1.0, Vec.Distance(vec7, vec6));
			v = Cap(v, num41 * 1.5);
			v3 = Cap(v3, num41 * 1.5);
			v2 = Cap(v2, num41 * 3.0);
			v4 = Cap(v4, num41 * 3.0);
			Vec vec8 = vec6 - vec7;
			Vec vec9 = vec8 * 10.0 - v * 6.0 - v3 * 4.0 - v2 * 1.5 + v4 * 0.5;
			Vec vec10 = vec8 * -15.0 + v * 8.0 + v3 * 7.0 + v2 * 1.5 - v4;
			Vec vec11 = vec8 * 6.0 - v * 3.0 - v3 * 3.0 - v2 * 0.5 + v4 * 0.5;
			return vec7 + v * num40 + v2 * (num40 * num40 * 0.5) + vec9 * (num40 * num40 * num40) + vec10 * (num40 * num40 * num40 * num40) + vec11 * (num40 * num40 * num40 * num40 * num40);
		}
		static Vec During(Action action, double at)
		{
			_ = action.Object;
			if (action.Spinner != null)
			{
				return action.Spinner.At(at);
			}
			return action.Slider?.At(at) ?? action.Aim;
		}
		double Gaussian()
		{
			return Math.Sqrt(-2.0 * Math.Log(Math.Max(1E-10, random.NextDouble()))) * Math.Cos(Math.PI * 2.0 * random.NextDouble());
		}
		Vec Position(double t)
		{
			int num35 = Math.Clamp((int)Math.Floor((t - start) / 4.0), 0, frames.Count - 2);
			return Vec.Lerp(frames[num35].Position, frames[num35 + 1].Position, Math.Clamp((t - frames[num35].Time) / 4.0, 0.0, 1.0));
		}
		double TravelMs(Vec from, Vec to)
		{
			double num42 = Vec.Distance(from, to);
			return 1000.0 * rate * Math.Max((targetAccuracy == 100.0) ? Math.Cbrt(60.0 * num42 / (profile2.MaxJerk * 0.8)) : 0.0, Math.Max(1.875 * num42 / (((profile2.TravelMaxSpeed > 0.0) ? Math.Min(profile2.TravelMaxSpeed, profile2.MaxSpeed) : profile2.MaxSpeed) * 0.8), Math.Sqrt(5.774 * num42 / (((profile2.TravelMaxAcceleration > 0.0) ? Math.Min(profile2.TravelMaxAcceleration, profile2.MaxAcceleration) : profile2.MaxAcceleration) * 0.7))));
		}
	}

	private static double Smooth(double t)
	{
		return t * t * t * (10.0 + t * (-15.0 + 6.0 * t));
	}

	private static double TimingScale(Beatmap map, Mods mods, HumanProfile profile, double target)
	{
		Beatmap map2 = map;
		HumanProfile profile2 = profile;
		if (profile2.TimingSdMs <= 0.0)
		{
			return 1.0;
		}
		int circles = map2.Objects.Count((HitObject o) => o.Kind == ObjectKind.Circle || (o.Kind == ObjectKind.Slider && ClientRules.SliderHeadAccuracy(map2, mods)));
		int sliders = map2.Objects.Count((HitObject o) => o.Kind == ObjectKind.Slider && !ClientRules.SliderHeadAccuracy(map2, mods));
		int spinners = map2.Objects.Count((HitObject o) => o.Kind == ObjectKind.Spinner);
		if (circles == 0)
		{
			return 1.0;
		}
		double rate = ModRules.Rate(mods);
		double num = 0.15;
		double num2 = 15.0;
		if (Expected(num) <= target)
		{
			return num;
		}
		if (Expected(num2) >= target)
		{
			return num2;
		}
		for (int i = 0; i < 24; i++)
		{
			double num3 = (num + num2) * 0.5;
			if (Expected(num3) > target)
			{
				num = num3;
			}
			else
			{
				num2 = num3;
			}
		}
		return (num + num2) * 0.5;
		double Expected(double scale)
		{
			double num4 = 0.0;
			double num5 = 0.0;
			for (int j = -400; j <= 400; j++)
			{
				double num6 = (double)j / 80.0;
				double num7 = Math.Exp((0.0 - num6) * num6 / 2.0);
				double num8 = Math.Abs(profile2.TimingBiasMs + num6 * profile2.TimingSdMs) * scale * rate;
				int num9 = ClientRules.Timing(num8, map2);
				int num10 = ((num8 < ClientRules.Window(map2, 50)) ? 300 : 100);
				num4 += num7 * (double)(num9 * circles + num10 * sliders + 300 * spinners);
				num5 += num7;
			}
			return num4 / ((double)(3 * map2.Objects.Count) * num5);
		}
	}

	public static double NearestAccuracy(int count, double target)
	{
		if (count < 1)
		{
			throw new ArgumentOutOfRangeException("count");
		}
		double deficit = (100.0 - Math.Clamp(target, 0.0, 100.0)) * (double)count * 6.0 / 100.0;
		int num = (from d in Enumerable.Range(Math.Max(0, (int)Math.Floor(deficit) - 12), 25).Append(0).Append(6 * count)
				.Where(delegate(int d)
				{
					bool flag = d <= 6 * count;
					if (flag)
					{
						bool flag2 = d == 0;
						if (!flag2)
						{
							bool flag3 = (uint)(d - 4) <= 2u;
							flag2 = flag3;
						}
						flag = flag2 || (d >= 8 && (d + 5) / 6 <= count);
					}
					return flag;
				})
			orderby Math.Abs((double)d - deficit), d
			select d).First();
		return 100.0 - (double)num * 100.0 / (double)(6 * count);
	}
}
