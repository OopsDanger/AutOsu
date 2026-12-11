using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

internal sealed class SpinnerContours
{
	internal sealed class Contour
	{
		private readonly Vec[] cos = new Vec[5];

		private readonly Vec[] sin = new Vec[5];

		public int GestureIndex { get; }

		public double MeanRadius { get; }

		public double Perimeter { get; }

		public bool Valid { get; }

		public Contour(double[] radii, int gestureIndex)
		{
			double[] radii2 = radii;
			GestureIndex = gestureIndex;
			MeanRadius = radii2.Average();
			Vec[] array = radii2.Select((double r, int k) => new Vec(Math.Cos(Math.PI * 2.0 * (double)k / (double)radii2.Length), Math.Sin(Math.PI * 2.0 * (double)k / (double)radii2.Length)) * r).ToArray();
			double[] array2 = new double[array.Length + 1];
			for (int i = 1; i <= array.Length; i++)
			{
				array2[i] = array2[i - 1] + Vec.Distance(array[(i - 1) % array.Length], array[i % array.Length]);
			}
			Vec[] array3 = new Vec[48];
			int j = 0;
			for (int l = 0; l < array3.Length; l++)
			{
				double num;
				for (num = array2[^1] * (double)l / (double)array3.Length; j + 1 < array.Length && array2[j + 1] < num; j++)
				{
				}
				array3[l] = Vec.Lerp(array[j], array[(j + 1) % array.Length], (num - array2[j]) / (array2[j + 1] - array2[j]));
			}
			Vec[] array4 = array3;
			foreach (Vec vec in array4)
			{
				cos[0] += vec / array3.Length;
			}
			for (int n = 1; n < cos.Length; n++)
			{
				for (int num2 = 0; num2 < array3.Length; num2++)
				{
					cos[n] += array3[num2] * (2.0 * Math.Cos(Math.PI * 2.0 * (double)n * (double)num2 / (double)array3.Length) / (double)array3.Length);
					sin[n] += array3[num2] * (2.0 * Math.Sin(Math.PI * 2.0 * (double)n * (double)num2 / (double)array3.Length) / (double)array3.Length);
				}
			}
			Valid = true;
			double num3 = 0.0;
			for (int num4 = 0; num4 < 192; num4++)
			{
				(Vec Position, Vec Derivative) tuple = At(Math.PI * 2.0 * (double)num4 / 192.0);
				Vec item = tuple.Position;
				Vec item2 = tuple.Derivative;
				double length = item.Length;
				bool flag = ((length < 25.0 || length > 400.0) ? true : false);
				if (flag || item2.Length < 5.0 || item.X * item2.Y - item.Y * item2.X <= 0.0)
				{
					Valid = false;
				}
				num3 += item2.Length * (Math.PI * 2.0) / 192.0;
			}
			Perimeter = num3;
		}

		public (Vec Position, Vec Derivative) At(double phase)
		{
			Vec item = cos[0];
			Vec item2 = new Vec(0.0, 0.0);
			for (int i = 1; i < cos.Length; i++)
			{
				double num = Math.Cos((double)i * phase);
				double num2 = Math.Sin((double)i * phase);
				item += cos[i] * num + sin[i] * num2;
				item2 += (sin[i] * num - cos[i] * num2) * i;
			}
			return (Position: item, Derivative: item2);
		}
	}

	internal sealed class Sequence
	{
		[CompilerGenerated]
		private double[] _003Ctimes_003EP;

		[CompilerGenerated]
		private Contour[] _003Cselected_003EP;

		public int[] GestureIndices => _003Cselected_003EP.Select((Contour c) => c.GestureIndex).Distinct().ToArray();

		public Sequence(double[] times, Contour[] selected)
		{
			_003Ctimes_003EP = times;
			_003Cselected_003EP = selected;
		}

		public (Vec Position, Vec Derivative, double Perimeter) At(double sourceTime, double phase)
		{
			int num = 0;
			int num2 = _003Ctimes_003EP.Length - 2;
			while (num < num2)
			{
				int num3 = (num + num2 + 1) / 2;
				if (_003Ctimes_003EP[num3] <= sourceTime)
				{
					num = num3;
				}
				else
				{
					num2 = num3 - 1;
				}
			}
			double num4 = Math.Clamp((sourceTime - _003Ctimes_003EP[num]) / (_003Ctimes_003EP[num + 1] - _003Ctimes_003EP[num]), 0.0, 1.0);
			num4 = num4 * num4 * num4 * (10.0 + num4 * (-15.0 + 6.0 * num4));
			(Vec, Vec) tuple = _003Cselected_003EP[num].At(phase);
			(Vec, Vec) tuple2 = _003Cselected_003EP[num + 1].At(phase);
			return (Position: Vec.Lerp(tuple.Item1, tuple2.Item1, num4) + new Vec(256.0, 192.0), Derivative: Vec.Lerp(tuple.Item2, tuple2.Item2, num4), Perimeter: _003Cselected_003EP[num].Perimeter + (_003Cselected_003EP[num + 1].Perimeter - _003Cselected_003EP[num].Perimeter) * num4);
		}
	}

	private const int Knots = 24;

	private static readonly ConditionalWeakTable<HumanProfile, SpinnerContours> Cache = new ConditionalWeakTable<HumanProfile, SpinnerContours>();

	private readonly Contour[] loops;

	private SpinnerContours(HumanProfile profile)
	{
		loops = (profile.SharedStyle ? (from c in SharedHumanStyle.Data.Contours.Select((double[] r, int i) => new Contour(r, i))
			where c.Valid
			select c).ToArray() : (from c in profile.SpinnerGestures.SelectMany((SpinnerGesture g, int i) => from r in Extract(g)
				select new Contour(r, i))
			where c.Valid
			select c).ToArray());
	}

	public static SpinnerContours For(HumanProfile profile)
	{
		return Cache.GetValue(profile, (HumanProfile p) => new SpinnerContours(p));
	}

	private static IEnumerable<double[]> Extract(SpinnerGesture gesture)
	{
		Vec[] trace = gesture.Trace;
		if (trace.Length < 4 || trace.Any((Vec p) => !p.IsFinite))
		{
			yield break;
		}
		double[] radii = trace.Select((Vec p) => Vec.Distance(p, new Vec(256.0, 192.0))).ToArray();
		if (radii.Any((double r) => (r < 25.0 || r > 400.0) ? true : false))
		{
			yield break;
		}
		double[] angles = new double[trace.Length];
		angles[0] = Math.Atan2(trace[0].Y - 192.0, trace[0].X - 256.0);
		for (int j = 1; j < trace.Length; j++)
		{
			angles[j] = angles[j - 1] + Math.IEEERemainder(Math.Atan2(trace[j].Y - 192.0, trace[j].X - 256.0) - angles[j - 1], Math.PI * 2.0);
		}
		double direction = Math.Sign(angles[^1] - angles[0]);
		if (direction == 0.0)
		{
			yield break;
		}
		for (int k = 0; k < angles.Length; k++)
		{
			angles[k] *= direction;
		}
		if (Enumerable.Range(1, angles.Length - 1).Any((int i) => angles[i] < angles[i - 1] - 0.001))
		{
			yield break;
		}
		int num = (int)Math.Ceiling(angles[0] / (Math.PI * 2.0));
		int last = (int)Math.Floor(angles[^1] / (Math.PI * 2.0));
		int at = 0;
		for (int turn = num; turn < last; turn++)
		{
			double[] array = new double[24];
			for (int l = 0; l < 24; l++)
			{
				double num2;
				for (num2 = ((double)turn + (double)l / 24.0) * (Math.PI * 2.0); at + 1 < angles.Length && angles[at + 1] < num2; at++)
				{
				}
				int num3 = Math.Min(at + 1, angles.Length - 1);
				double num4 = ((angles[num3] > angles[at]) ? Math.Clamp((num2 - angles[at]) / (angles[num3] - angles[at]), 0.0, 1.0) : 0.0);
				array[(direction > 0.0) ? l : ((24 - l) % 24)] = radii[at] + (radii[num3] - radii[at]) * num4;
			}
			yield return array;
		}
	}

	public Sequence? Create(SpinnerGesture gesture, double duration, Random random)
	{
		double typical = Statistics.Percentile(gesture.Trace.Select((Vec p) => Vec.Distance(p, new Vec(256.0, 192.0))), 0.5);
		Contour[] array = loops.Where((Contour l) => l.MeanRadius >= typical * 0.65 && l.MeanRadius <= typical * 1.5).ToArray();
		if (array.Length < 2)
		{
			array = loops;
		}
		if (array.Length == 0)
		{
			return null;
		}
		return Schedule(array, duration, random);
	}

	public Sequence? CreateShared(double duration, Random random)
	{
		return Schedule(loops, duration, random);
	}

	private static Sequence? Schedule(Contour[] candidates, double duration, Random random)
	{
		if (candidates.Length == 0)
		{
			return null;
		}
		List<double> list = new List<double> { 0.0 };
		List<Contour> list2 = new List<Contour>();
		int num = -1;
		while (list[list.Count - 1] < duration + 1000.0)
		{
			int num2 = random.Next(candidates.Length);
			if (candidates.Length > 1 && num2 == num)
			{
				num2 = (num2 + 1 + random.Next(candidates.Length - 1)) % candidates.Length;
			}
			list2.Add(candidates[num2]);
			num = num2;
			list.Add(list[list.Count - 1] + 180.0 + random.NextDouble() * 120.0);
		}
		list2.Add(candidates[random.Next(candidates.Length)]);
		return new Sequence(list.ToArray(), list2.ToArray());
	}
}
