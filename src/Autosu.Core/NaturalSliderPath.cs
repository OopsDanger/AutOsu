using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

internal sealed class NaturalSliderPath
{
	private readonly (double T, Vec P)[] points;

	public NaturalSliderPath(SliderPath path, double radius)
	{
		IReadOnlyList<Vec> source = path.Points;
		double[] lengths = new double[source.Count];
		for (int j = 1; j < source.Count; j++)
		{
			lengths[j] = lengths[j - 1] + Vec.Distance(source[j - 1], source[j]);
		}
		SortedSet<int> sortedSet = new SortedSet<int>
		{
			0,
			source.Count - 1
		};
		Stack<(int, int)> stack = new Stack<(int, int)>();
		stack.Push((0, source.Count - 1));
		while (stack.Count > 0)
		{
			(int, int) tuple = stack.Pop();
			int item = tuple.Item1;
			int item2 = tuple.Item2;
			double num = radius * 0.6;
			int num2 = -1;
			for (int k = item + 1; k < item2; k++)
			{
				double t = (lengths[k] - lengths[item]) / Math.Max(0.001, lengths[item2] - lengths[item]);
				double num3 = Vec.Distance(source[k], Vec.Lerp(source[item], source[item2], t));
				if (num3 > num)
				{
					num = num3;
					num2 = k;
				}
			}
			if (num2 >= 0)
			{
				sortedSet.Add(num2);
				stack.Push((item, num2));
				stack.Push((num2, item2));
			}
		}
		points = sortedSet.Select((int i) => (lengths[i] / Math.Max(0.001, lengths[^1]), source[i])).ToArray();
	}

	public Vec At(double progress)
	{
		progress = Math.Clamp(progress, 0.0, 1.0);
		int i;
		for (i = 0; i + 1 < points.Length && points[i + 1].T < progress; i++)
		{
		}
		if (i + 1 == points.Length)
		{
			return points[i].P;
		}
		return Vec.Lerp(points[i].P, points[i + 1].P, Math.Clamp((progress - points[i].T) / Math.Max(0.001, points[i + 1].T - points[i].T), 0.0, 1.0));
	}
}
