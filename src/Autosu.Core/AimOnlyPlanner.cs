using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

public static class AimOnlyPlanner
{
	public static AimOnlyPlan Build(Beatmap map, Mods mods, CancellationToken cancellation = default(CancellationToken), double? stars = null)
	{
		ExecutionPolicy.Validate(ControlMode.AimOnly, mods);
		SliderTickPlan.Validate(map, cancellation);
		AbilityAdaptation adaptation;
		HumanProfile profile = AdaptiveHumanPlanner.Ability(map, mods, stars, out adaptation)with
		{
			NaturalSliders = false
		};
		PlayPlan playPlan = HumanPlanner.BuildMotionOnly(map, mods, profile, cancellation);
		AimOnlyPlan plan = new AimOnlyPlan(map, ModRules.Normalize(mods), profile, adaptation, playPlan.Frames.Select((PlannedFrame f) => new AimFrame(f.Time, f.Position)).ToArray(), playPlan.PerceivedTimes, playPlan.MovementStarts, Array.Empty<MotionLimit>());
		List<MotionLimit> limits = new List<MotionLimit>();
		foreach (HitObject @object in map.Objects)
		{
			cancellation.ThrowIfCancellationRequested();
			if (@object.Kind == ObjectKind.Spinner)
			{
				continue;
			}
			Check(@object, "head", @object.Start, map.Radius);
			if (@object.Kind != ObjectKind.Slider || @object.End <= @object.Start)
			{
				continue;
			}
			SliderTickPlan sliderTickPlan = SliderTickPlan.For(map, @object);
			double spacing = sliderTickPlan.Spacing;
			for (int i = 0; i < @object.Spans; i++)
			{
				for (int j = 1; j <= sliderTickPlan.TicksPerSpan; j++)
				{
					if ((j & 0xFF) == 1)
					{
						cancellation.ThrowIfCancellationRequested();
					}
					Check(@object, "tick", @object.Start + (double)i * @object.SpanDuration + (double)j * spacing, map.Radius * 2.4);
				}
				if (i + 1 < @object.Spans)
				{
					Check(@object, "repeat", @object.Start + (double)(i + 1) * @object.SpanDuration, map.Radius * 2.4);
				}
			}
			Check(@object, "tail", ClientRules.SliderTail(map, @object), map.Radius * 2.4);
		}
		return plan with
		{
			Limits = limits,
			PlannedPeaks = SpinnerMotion.Measure(plan.Frames.Select((AimFrame f) => f.Position).ToArray(), 0.004 / ModRules.Rate(mods))
		};
		void Check(HitObject o, string component, double at, double radius)
		{
			double num = Vec.Distance(plan.At(at), o.PositionAt(at));
			if (num > radius)
			{
				limits.Add(new MotionLimit(o.Index, component, at, num, "motion budget or overlapping heads; no intentional component sacrifice"));
			}
		}
	}
}
