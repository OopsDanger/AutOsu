using System;

namespace Autosu.Core;

internal sealed class SliderMotion
{
	private readonly HitObject slider;

	private readonly Vec initialOffset;

	private readonly Vec[] knots;

	private readonly double step;

	private readonly double blendDuration;

	public SliderMotion(HitObject slider, Vec aim, double radius, HumanProfile profile, double rate, bool straight, HumanSliderStrategy strategy = HumanSliderStrategy.NaturalFollow)
	{
		HitObject slider2 = slider;
		this.slider = slider2;
		initialOffset = aim - slider2.Position;
		Random random = new Random(profile.Seed ^ (slider2.Index * 397) ^ (int)slider2.Start ^ 0x534C4944);
		step = (80.0 + random.NextDouble() * 40.0) * rate;
		blendDuration = Math.Min(160.0 * rate, Math.Max(40.0 * rate, (slider2.End - slider2.Start) * 0.3));
		double num = (12.0 + random.NextDouble() * 20.0) * rate;
		double num2 = (24.0 + random.NextDouble() * 20.0) * rate;
		if (profile.AdaptiveMotion)
		{
			double num3 = Math.Clamp(radius / Math.Max(1.0, (slider2.Path?.Length ?? 0.0) / Math.Max(0.001, slider2.SpanDuration / 1000.0 / rate) * 0.08), 0.2, 1.0);
			num *= num3;
			num2 *= num3;
			step *= Math.Max(0.5, num3);
		}
		int num4 = (int)Math.Ceiling((slider2.End - slider2.Start) / step) + 4;
		knots = new Vec[num4];
		Vec vec = initialOffset;
		double num5 = radius * Math.Clamp(profile.AimOffsetFraction * 1.4, 0.3, 0.65);
		NaturalSliderPath simplified = ((strategy == HumanSliderStrategy.Smoothed && slider2.Path != null) ? new NaturalSliderPath(slider2.Path, radius) : null);
		for (int i = 0; i < num4; i++)
		{
			double num6 = slider2.Start + (double)(i - 1) * step;
			double num7 = random.NextDouble() * (Math.PI * 2.0);
			vec = vec * 0.7 + new Vec(Math.Cos(num7), Math.Sin(num7)) * num5 * 0.3;
			Vec vec2 = Path(num6 - num) * 0.5 + (Path(num6 - num - num2) + Path(num6 - num + num2)) * 0.25;
			Vec vec3 = ((simplified == null) ? slider2.PositionAt(num6) : Path(num6));
			Vec vec4 = vec2 - vec3 + vec;
			double num8 = Math.Pow(1.0 + Math.Pow(vec4.Length / Math.Max(1.0, radius * 0.95), 4.0), -0.25);
			knots[i] = vec3 + vec4 * num8;
		}
		Vec Path(double at)
		{
			if (slider2.Path == null || (!straight && simplified == null))
			{
				return slider2.PositionAt(at);
			}
			double num9 = Math.Clamp((at - slider2.Start) / slider2.SpanDuration, 0.0, slider2.Spans);
			int num10 = Math.Min(slider2.Spans - 1, (int)num9);
			double num11 = num9 - (double)num10;
			if (((uint)num10 & (true ? 1u : 0u)) != 0)
			{
				num11 = 1.0 - num11;
			}
			return slider2.Position + ((simplified == null) ? Vec.Lerp(slider2.Path.At(0.0), slider2.Path.At(1.0), num11) : simplified.At(num11));
		}
	}

	public Vec At(double time)
	{
		if (time <= slider.Start)
		{
			return slider.Position + initialOffset;
		}
		double num = Math.Clamp(time, slider.Start, slider.End);
		double num2 = (num - slider.Start) / step + 1.0;
		int lo = (int)num2;
		double num3 = num2 - (double)lo;
		Vec b = (P(-1) * Math.Pow(1.0 - num3, 3.0) + P(0) * (3.0 * num3 * num3 * num3 - 6.0 * num3 * num3 + 4.0) + P(1) * (-3.0 * num3 * num3 * num3 + 3.0 * num3 * num3 + 3.0 * num3 + 1.0) + P(2) * (num3 * num3 * num3)) / 6.0;
		double num4 = Math.Clamp((num - slider.Start) / blendDuration, 0.0, 1.0);
		double t = num4 * num4 * num4 * (10.0 + num4 * (-15.0 + 6.0 * num4));
		return Vec.Lerp(slider.PositionAt(num) + initialOffset, b, t);
		Vec P(int delta)
		{
			return knots[Math.Clamp(lo + delta, 0, knots.Length - 1)];
		}
	}
}
