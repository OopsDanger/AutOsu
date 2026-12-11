using System;

namespace Autosu.Core;

public readonly record struct Vec(double X, double Y)
{
	public double Length => Math.Sqrt(X * X + Y * Y);

	public bool IsFinite
	{
		get
		{
			if (double.IsFinite(X))
			{
				return double.IsFinite(Y);
			}
			return false;
		}
	}

	public static Vec operator +(Vec a, Vec b)
	{
		return new Vec(a.X + b.X, a.Y + b.Y);
	}

	public static Vec operator -(Vec a, Vec b)
	{
		return new Vec(a.X - b.X, a.Y - b.Y);
	}

	public static Vec operator *(Vec a, double s)
	{
		return new Vec(a.X * s, a.Y * s);
	}

	public static Vec operator /(Vec a, double s)
	{
		return a * (1.0 / s);
	}

	public static Vec Lerp(Vec a, Vec b, double t)
	{
		return a + (b - a) * t;
	}

	public static double Distance(Vec a, Vec b)
	{
		return (a - b).Length;
	}
}
