using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Autosu.Core;

public sealed class SliderPath
{
	private readonly Vec[] points;

	private readonly double[] lengths;

	public double Length { get; }

	public IReadOnlyList<Vec> Points => points;

	public SliderPath(char kind, IReadOnlyList<Vec> control, double requestedLength)
	{
		List<Vec> list = new List<Vec>();
		if (control.Count == 0)
		{
			control = new _003C_003Ez__ReadOnlySingleElementList<Vec>(new Vec(0.0, 0.0));
		}
		if (kind == 'L')
		{
			list.AddRange(control);
		}
		else if (kind != 'P' || control.Count != 3 || !Arc(control, list))
		{
			if (kind == 'C')
			{
				Catmull(control, list);
			}
			else
			{
				List<Vec> list2 = new List<Vec> { control[0] };
				for (int i = 1; i < control.Count; i++)
				{
					Vec vec = control[i];
					List<Vec> list3 = list2;
					if (vec == list3[list3.Count - 1] && list2.Count > 1)
					{
						Bezier(list2, list, 0);
						int num = 1;
						List<Vec> list4 = new List<Vec>(num);
						CollectionsMarshal.SetCount(list4, num);
						Span<Vec> span = CollectionsMarshal.AsSpan(list4);
						int num2 = 0;
						span[num2] = control[i];
						num2++;
						list2 = list4;
					}
					else
					{
						list2.Add(control[i]);
					}
				}
				Bezier(list2, list, 0);
			}
		}
		List<Vec> list5 = new List<Vec>();
		foreach (Vec item in list)
		{
			if (list5.Count != 0)
			{
				if (!(Vec.Distance(list5[list5.Count - 1], item) > 1E-08))
				{
					continue;
				}
			}
			list5.Add(item);
		}
		if (list5.Count == 0)
		{
			list5.Add(control[0]);
		}
		List<Vec> list6 = new List<Vec> { list5[0] };
		List<double> list7 = new List<double> { 0.0 };
		double num3 = Math.Max(0.0, requestedLength);
		for (int j = 1; j < list5.Count; j++)
		{
			if (!(list7[list7.Count - 1] < num3))
			{
				break;
			}
			double num4 = Vec.Distance(list6[list6.Count - 1], list5[j]);
			if (!(num4 <= 0.0))
			{
				double num5 = Math.Min(num4, num3 - list7[list7.Count - 1]);
				list6.Add(Vec.Lerp(list6[list6.Count - 1], list5[j], num5 / num4));
				list7.Add(list7[list7.Count - 1] + num5);
			}
		}
		if (list7[list7.Count - 1] < num3 && list6.Count > 1)
		{
			Vec vec2 = list6[list6.Count - 1] - list6[list6.Count - 2];
			list6.Add(list6[list6.Count - 1] + vec2 / vec2.Length * (num3 - list7[list7.Count - 1]));
			list7.Add(num3);
		}
		points = list6.ToArray();
		lengths = list7.ToArray();
		Length = lengths[^1];
	}

	public Vec At(double progress)
	{
		if (points.Length == 1 || Length <= 0.0)
		{
			return points[0];
		}
		double num = Math.Clamp(progress, 0.0, 1.0) * Length;
		int num2 = Array.BinarySearch(lengths, num);
		if (num2 >= 0)
		{
			return points[num2];
		}
		num2 = Math.Clamp(~num2 - 1, 0, points.Length - 2);
		return Vec.Lerp(points[num2], points[num2 + 1], (num - lengths[num2]) / (lengths[num2 + 1] - lengths[num2]));
	}

	public double ChordDeviation()
	{
		double num = 0.0;
		for (int i = 0; i <= 256; i++)
		{
			num = Math.Max(num, Vec.Distance(At((double)i / 256.0), Vec.Lerp(At(0.0), At(1.0), (double)i / 256.0)));
		}
		return num;
	}

	private static void Bezier(IReadOnlyList<Vec> cp, List<Vec> result, int depth)
	{
		IReadOnlyList<Vec> cp2 = cp;
		if (cp2.Count == 1)
		{
			result.Add(cp2[0]);
			return;
		}
		IReadOnlyList<Vec> readOnlyList = cp2;
		Vec chord = readOnlyList[readOnlyList.Count - 1] - cp2[0];
		double num = cp2.Max((Vec p) => (!(chord.Length > 0.0)) ? Vec.Distance(p, cp2[0]) : (Math.Abs((p.X - cp2[0].X) * chord.Y - (p.Y - cp2[0].Y) * chord.X) / chord.Length));
		double num2 = 0.0;
		for (int i = 1; i < cp2.Count; i++)
		{
			num2 += Vec.Distance(cp2[i - 1], cp2[i]);
		}
		if (depth >= 18 || (num <= 0.15 && num2 - chord.Length <= 0.15))
		{
			result.Add(cp2[0]);
			IReadOnlyList<Vec> readOnlyList2 = cp2;
			result.Add(readOnlyList2[readOnlyList2.Count - 1]);
			return;
		}
		Vec[] array = cp2.ToArray();
		Vec[] array2 = new Vec[cp2.Count];
		Vec[] array3 = new Vec[cp2.Count];
		array2[0] = array[0];
		array3[^1] = array[^1];
		for (int j = 1; j < cp2.Count; j++)
		{
			for (int k = 0; k < cp2.Count - j; k++)
			{
				array[k] = (array[k] + array[k + 1]) / 2.0;
			}
			array2[j] = array[0];
			array3[cp2.Count - 1 - j] = array[cp2.Count - 1 - j];
		}
		Bezier(array2, result, depth + 1);
		Bezier(array3, result, depth + 1);
	}

	private static bool Arc(IReadOnlyList<Vec> cp, List<Vec> path)
	{
		Vec a = cp[0];
		Vec vec = cp[1];
		Vec vec2 = cp[2];
		double num = 2.0 * (a.X * (vec.Y - vec2.Y) + vec.X * (vec2.Y - a.Y) + vec2.X * (a.Y - vec.Y));
		if (Math.Abs(num) < 1E-06)
		{
			return false;
		}
		double num2 = a.X * a.X + a.Y * a.Y;
		double num3 = vec.X * vec.X + vec.Y * vec.Y;
		double num4 = vec2.X * vec2.X + vec2.Y * vec2.Y;
		Vec vec3 = new Vec((num2 * (vec.Y - vec2.Y) + num3 * (vec2.Y - a.Y) + num4 * (a.Y - vec.Y)) / num, (num2 * (vec2.X - vec.X) + num3 * (a.X - vec2.X) + num4 * (vec.X - a.X)) / num);
		double num5 = Math.Atan2(a.Y - vec3.Y, a.X - vec3.X);
		double num6 = Positive(Math.Atan2(vec2.Y - vec3.Y, vec2.X - vec3.X) - num5);
		if (Positive(Math.Atan2(vec.Y - vec3.Y, vec.X - vec3.X) - num5) > num6)
		{
			num6 -= Math.PI * 2.0;
		}
		double num7 = Vec.Distance(a, vec3);
		int num8 = Math.Clamp((int)Math.Ceiling(Math.Abs(num6) * Math.Sqrt(Math.Max(1.0, num7) / 0.3)), 8, 10000);
		for (int i = 0; i <= num8; i++)
		{
			path.Add(vec3 + new Vec(Math.Cos(num5 + num6 * (double)i / (double)num8), Math.Sin(num5 + num6 * (double)i / (double)num8)) * num7);
		}
		return true;
		static double Positive(double angle)
		{
			return (angle % (Math.PI * 2.0) + Math.PI * 2.0) % (Math.PI * 2.0);
		}
	}

	private static void Catmull(IReadOnlyList<Vec> cp, List<Vec> result)
	{
		for (int i = 0; i + 1 < cp.Count; i++)
		{
			Vec vec = cp[Math.Max(0, i - 1)];
			Vec vec2 = cp[i];
			Vec vec3 = cp[i + 1];
			Vec vec4 = ((i + 2 < cp.Count) ? cp[i + 2] : (vec3 * 2.0 - vec2));
			for (int j = 0; j <= 100; j++)
			{
				double num = (double)j / 100.0;
				double num2 = num * num;
				double num3 = num2 * num;
				result.Add((vec2 * 2.0 + (vec3 - vec) * num + (vec * 2.0 - vec2 * 5.0 + vec3 * 4.0 - vec4) * num2 + (vec2 * 3.0 - vec - vec3 * 3.0 + vec4) * num3) / 2.0);
			}
		}
	}
}
