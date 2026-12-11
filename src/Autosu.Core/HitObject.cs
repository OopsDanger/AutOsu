using System;

namespace Autosu.Core;

public sealed class HitObject
{
	public int Index { get; set; }

	public Vec Position { get; set; }

	public double Start { get; set; }

	public double End { get; set; }

	public ObjectKind Kind { get; set; }

	public SliderPath? Path { get; set; }

	public int Spans { get; set; } = 1;


	public double SpanDuration => (End - Start) / (double)Spans;

	public Vec PositionAt(double time)
	{
		if (Path == null || End <= Start)
		{
			return Position;
		}
		double num = Math.Clamp((time - Start) / SpanDuration, 0.0, Spans);
		int num2 = Math.Min(Spans - 1, (int)num);
		double num3 = num - (double)num2;
		if (((uint)num2 & (true ? 1u : 0u)) != 0)
		{
			num3 = 1.0 - num3;
		}
		return Position + Path.At(num3);
	}
}
