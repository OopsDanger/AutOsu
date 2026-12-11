using System;
using System.Linq;
using System.Threading;

namespace Autosu.Core;

public sealed record SliderTickPlan(double Spacing, int TicksPerSpan, int Spans)
{
	public static SliderTickPlan For(Beatmap map, HitObject o)
	{
		HitObject o2 = o;
		if (!double.IsFinite(map.TickRate) || map.TickRate <= 0.0 || !double.IsFinite(o2.End - o2.Start))
		{
			throw new NotSupportedException("Invalid slider tick settings.");
		}
		double num = (map.Timing.LastOrDefault((TimingPoint t) => t.Uninherited && t.BeatLength > 0.0 && t.Time <= o2.Start)?.BeatLength ?? 500.0) / Math.Max(0.1, map.TickRate);
		double num2 = Math.Max(0.0, Math.Ceiling((o2.SpanDuration - 10.0) / num) - 1.0);
		if (!double.IsFinite(num) || num <= 0.0 || !double.IsFinite(num2) || o2.Spans < 1 || num2 > 100000.0 || num2 * (double)o2.Spans + (double)o2.Spans > 100000.0)
		{
			throw new NotSupportedException("Slider component count exceeds planning capacity (100,000 per slider).");
		}
		return new SliderTickPlan(num, (int)num2, o2.Spans);
	}

	public static void Validate(Beatmap map, CancellationToken cancellation = default(CancellationToken))
	{
		long num = 0L;
		foreach (HitObject @object in map.Objects)
		{
			cancellation.ThrowIfCancellationRequested();
			if (@object.Kind == ObjectKind.Slider)
			{
				SliderTickPlan sliderTickPlan = For(map, @object);
				num += (long)(sliderTickPlan.TicksPerSpan + 1) * (long)sliderTickPlan.Spans;
				if (num > 500000)
				{
					throw new NotSupportedException("Beatmap slider components exceed planning capacity.");
				}
			}
		}
	}
}
