using System;

namespace Autosu.Core;

public static class TriangularWait
{
	public static double Sample(double u, double low, double high, double mode)
	{
		double num = high - low;
		if (!(num > 0.0))
		{
			return low;
		}
		double num2 = Math.Clamp(mode, low, high);
		double num3 = (num2 - low) / num;
		return Math.Clamp((u < num3) ? (low + Math.Sqrt(Math.Max(0.0, u * num * (num2 - low)))) : (high - Math.Sqrt(Math.Max(0.0, (1.0 - u) * num * (high - num2)))), low, high);
	}
}
