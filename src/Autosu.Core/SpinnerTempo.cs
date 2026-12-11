using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

internal sealed class SpinnerTempo
{
	public sealed class Sequence
	{
		private readonly SpinnerTempo[] tempos;

		private readonly double[] starts;

		public Sequence(SpinnerGesture? first, IEnumerable<SpinnerGesture> gestures, double duration, Random random)
		{
			SpinnerTempo tempo = new SpinnerTempo(first);
			SpinnerTempo[] array = (from g in gestures
				where g.Trace.Length >= 4
				select new SpinnerTempo(g) into t
				where t.Mean >= tempo.Mean * 0.8 && t.Mean <= tempo.Mean * 1.2
				select t).ToArray();
			List<SpinnerTempo> list = new List<SpinnerTempo> { tempo };
			List<double> list2 = new List<double> { 0.0 };
			SpinnerTempo spinnerTempo;
			for (double num = (double)tempo.values.Length * 160.0; num < duration + 1000.0; num += (double)spinnerTempo.values.Length * 160.0)
			{
				spinnerTempo = ((array.Length != 0) ? array[random.Next(array.Length)] : tempo);
				list2.Add(num);
				list.Add(spinnerTempo);
			}
			tempos = list.ToArray();
			starts = list2.ToArray();
		}

		public double At(double sourceTime)
		{
			int i;
			for (i = 0; i + 1 < starts.Length && sourceTime >= starts[i + 1]; i++)
			{
			}
			double num = sourceTime - starts[i];
			SpinnerTempo spinnerTempo = tempos[i];
			if (i + 1 < starts.Length && sourceTime > starts[i + 1] - 480.0)
			{
				double t = (sourceTime - (starts[i + 1] - 480.0)) / 480.0;
				return spinnerTempo.At(num + (double)((i > 0) ? 480 : 0)) * (1.0 - Ease(t)) + tempos[i + 1].At(sourceTime - starts[i + 1] + 480.0) * Ease(t);
			}
			return spinnerTempo.At(num + (double)((i > 0) ? 480 : 0));
		}
	}

	private const double KnotMs = 160.0;

	private readonly double[] values;

	public double Mean { get; }

	public SpinnerTempo(SpinnerGesture? gesture)
	{
		if ((object)gesture == null)
		{
			values = new double[4] { 2.2, 2.2, 2.2, 2.2 };
			Mean = 2.2;
			return;
		}
		Vec[] trace = gesture.Trace;
		double num = Math.Max(160.0, (double)(trace.Length - 1) * 20.0);
		if (trace.Length < 4)
		{
			values = gesture.Samples.Select((SpinnerSample s) => Math.Abs(s.TurnsPerSecond)).ToArray();
			if (values.Length < 2)
			{
				values = new double[2] { 2.2, 2.2 };
			}
			Mean = values.Average();
			return;
		}
		double[] array = new double[trace.Length - 1];
		double num2 = 0.0;
		for (int i = 1; i < trace.Length; i++)
		{
			Vec vec = trace[i - 1] - new Vec(256.0, 192.0);
			Vec vec2 = trace[i] - new Vec(256.0, 192.0);
			double num3 = Math.IEEERemainder(Math.Atan2(vec2.Y, vec2.X) - Math.Atan2(vec.Y, vec.X), Math.PI * 2.0);
			num2 += num3;
			array[i - 1] = Math.Sqrt(Math.Pow(vec2.Length - vec.Length, 2.0) + Math.Pow((vec.Length + vec2.Length) * 0.5 * num3, 2.0));
		}
		Mean = Math.Abs(num2) / (Math.PI * 2.0) / (num / 1000.0);
		double num4 = array.Average();
		if (Mean < 0.1 || !double.IsFinite(Mean) || num4 <= 1E-09)
		{
			values = new double[4] { 2.2, 2.2, 2.2, 2.2 };
			Mean = 2.2;
			return;
		}
		int num5 = Math.Max(4, (int)Math.Ceiling(num / 160.0));
		values = new double[num5];
		for (int j = 0; j < num5; j++)
		{
			double num6 = 0.0;
			double num7 = 0.0;
			for (int k = 0; k < array.Length; k++)
			{
				double num8 = (((double)k + 0.5) * 20.0 - (double)j * 160.0) / 100.0;
				if (!(Math.Abs(num8) > 3.0))
				{
					double num9 = Math.Exp((0.0 - num8) * num8 / 2.0);
					num6 += array[k] * num9;
					num7 += num9;
				}
			}
			values[j] = ((num7 > 0.0 && num4 > 0.0) ? (Mean * num6 / (num7 * num4)) : Mean);
		}
		double num10 = Mean / values.Average();
		for (int l = 0; l < values.Length; l++)
		{
			values[l] *= num10;
		}
	}

	public static double Ease(double t)
	{
		t = Math.Clamp(t, 0.0, 1.0);
		return t * t * t * (10.0 + t * (-15.0 + 6.0 * t));
	}

	public double At(double sourceTime)
	{
		double num = sourceTime / 160.0;
		int lo = (int)Math.Floor(num);
		double num2 = num - (double)lo;
		double num3 = num2 * num2;
		double num4 = num3 * num2;
		return (P(-1) * Math.Pow(1.0 - num2, 3.0) + P(0) * (3.0 * num4 - 6.0 * num3 + 4.0) + P(1) * (-3.0 * num4 + 3.0 * num3 + 3.0 * num2 + 1.0) + P(2) * num4) / 6.0;
		double P(int offset)
		{
			return values[(lo + offset % values.Length + values.Length) % values.Length];
		}
	}
}
