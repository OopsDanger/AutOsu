using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public static class JudgementRules
{
	public static double SliderTailTime(HitObject slider)
	{
		return slider.End - Math.Min(36.0, (slider.End - slider.Start) * 0.5);
	}

	public static double Window300(double od)
	{
		return Math.Round(80.0 - 6.0 * od);
	}

	public static double Window100(double od)
	{
		return Math.Round(140.0 - 8.0 * od);
	}

	public static double Window50(double od)
	{
		return Math.Round(200.0 - 10.0 * od);
	}

	public static int TimingValue(double error, double od)
	{
		error = Math.Abs(error);
		if (!(error < Window300(od)))
		{
			if (!(error < Window100(od)))
			{
				if (!(error < Window50(od)))
				{
					return 0;
				}
				return 50;
			}
			return 100;
		}
		return 300;
	}

	public static double Accuracy(IEnumerable<int> values)
	{
		int[] array = values.ToArray();
		if (array.Length != 0)
		{
			return (double)array.Sum() / (3.0 * (double)array.Length);
		}
		return 0.0;
	}
}
