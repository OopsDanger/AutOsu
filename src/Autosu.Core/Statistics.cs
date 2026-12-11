using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public static class Statistics
{
	public static double Percentile(IEnumerable<double> source, double p)
	{
		double[] array = source.Order().ToArray();
		if (array.Length == 0)
		{
			return 0.0;
		}
		double num = (double)(array.Length - 1) * p;
		int num2 = (int)num;
		return array[num2] + (array[Math.Min(num2 + 1, array.Length - 1)] - array[num2]) * (num - (double)num2);
	}
}
