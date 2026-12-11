using System;

namespace Autosu.Core;

public sealed class OpeningWander
{
	private readonly Vec origin;

	private readonly double start;

	private readonly double stop;

	private readonly double rate;

	private readonly double ax;

	private readonly double ay;

	private readonly double phase;

	public OpeningWander(Vec origin, double start, double visibility, double rate, int seed, Vec minimum, Vec maximum)
	{
		this.origin = origin;
		this.start = start;
		this.rate = rate;
		stop = visibility;
		Random random = new Random(seed ^ 0x49444C45);
		phase = random.NextDouble() * (Math.PI * 2.0);
		double num = 20.0 + random.NextDouble() * 20.0;
		ax = Math.Max(0.0, Math.Min(num / (2.0 * Math.Sqrt(2.0)), Math.Min(origin.X - minimum.X, maximum.X - origin.X) / 2.0));
		ay = Math.Max(0.0, Math.Min(num / (2.0 * Math.Sqrt(2.0)), Math.Min(origin.Y - minimum.Y, maximum.Y - origin.Y) / 2.0));
	}

	public Vec At(double song)
	{
		double num = Math.Max(0.0, (stop - start) / 1000.0 / rate);
		double num2 = Math.Clamp((song - start) / 1000.0 / rate, 0.0, num);
		double num3 = ((num2 < 0.35) ? (0.35 * Integrated(num2 / 0.35)) : (num2 - 0.175));
		double num4 = Math.Max(0.35, num - 0.15);
		if (num2 > num4)
		{
			double x2 = Math.Clamp((num2 - num4) / 0.15, 0.0, 1.0);
			num3 -= 0.15 * Integrated(x2);
		}
		double num5 = num3 * 2.0;
		return origin + new Vec(ax * (Math.Sin(num5 + phase) - Math.Sin(phase)), ay * (Math.Sin(num5 * 0.83 + phase + 0.7) - Math.Sin(phase + 0.7)));
		static double Integrated(double x)
		{
			return x * x * x - x * x * x * x * 0.5;
		}
	}
}
