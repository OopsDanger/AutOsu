using System;

namespace Autosu.Core;

internal sealed class SpinnerRetiming
{
	private readonly Vec[] path;

	private readonly double[] progress;

	private readonly double dt;

	public SpinnerRetiming(Vec[] path, double dt, double duration, HumanProfile profile)
	{
		this.path = path;
		this.dt = dt;
		int num = path.Length;
		double[] array = new double[num];
		double[] array2 = new double[num];
		double[] array3 = new double[num];
		for (int j = 1; j < num; j++)
		{
			array[j] = Vec.Distance(path[j], path[j - 1]);
		}
		for (int k = 1; k < num - 1; k++)
		{
			if (!(array[k] < 1E-08) && !(array[k + 1] < 1E-08))
			{
				Vec a = (path[k] - path[k - 1]) / array[k];
				Vec b = (path[k + 1] - path[k]) / array[k + 1];
				array2[k] = Vec.Distance(a, b) / ((array[k] + array[k + 1]) * 0.5);
			}
		}
		array2[0] = array2[1];
		array2[^1] = array2[^2];
		double num2 = Math.Min(profile.MaxJerk, profile.MaxAcceleration * 150.0);
		for (int l = 0; l < num; l++)
		{
			double val = ((l == 0) ? array[1] : array[l]) / dt;
			double num3 = array2[l];
			double num4 = ((l > 0) ? (Math.Abs(num3 - array2[l - 1]) / Math.Max(1E-06, array[l])) : 0.0);
			array3[l] = Math.Min(val, Math.Min(profile.MaxSpeed * 0.82, Math.Min(Math.Sqrt(profile.MaxAcceleration * 0.45 / Math.Max(1E-09, num3)), Math.Cbrt(num2 * 0.32 / Math.Max(1E-12, num3 * num3 + num4)))));
		}
		double num5 = profile.MaxAcceleration * 0.35;
		for (int m = 1; m < num; m++)
		{
			array3[m] = Math.Min(array3[m], Math.Sqrt(array3[m - 1] * array3[m - 1] + 2.0 * num5 * array[m]));
		}
		for (int num6 = num - 2; num6 >= 0; num6--)
		{
			array3[num6] = Math.Min(array3[num6], Math.Sqrt(array3[num6 + 1] * array3[num6 + 1] + 2.0 * num5 * array[num6 + 1]));
		}
		double[] array4 = new double[num];
		for (int n = 1; n < num; n++)
		{
			array4[n] = array4[n - 1] + ((array[n] < 1E-10) ? 0.0 : (2.0 * array[n] / Math.Max(1E-09, array3[n] + array3[n - 1])));
		}
		int count = (int)Math.Ceiling(duration / dt) + 40;
		double[] inverse = new double[count];
		int num7 = 0;
		for (int num8 = 0; num8 < count; num8++)
		{
			double num9;
			for (num9 = (double)num8 * dt; num7 + 1 < num && array4[num7 + 1] < num9; num7++)
			{
			}
			int num10 = Math.Min(num7 + 1, num - 1);
			inverse[num8] = (double)num7 + ((array4[num10] > array4[num7]) ? Math.Clamp((num9 - array4[num7]) / (array4[num10] - array4[num7]), 0.0, 1.0) : 0.0);
		}
		progress = new double[count];
		double num11 = 0.0;
		double[] array5 = new double[31];
		for (int num12 = -15; num12 <= 15; num12++)
		{
			double num13 = (double)num12 * dt / 0.02;
			array5[num12 + 15] = Math.Exp((0.0 - num13) * num13 / 2.0);
			num11 += array5[num12 + 15];
		}
		for (int num14 = 0; num14 < count; num14++)
		{
			for (int num15 = -15; num15 <= 15; num15++)
			{
				progress[num14] += Get(num14 + num15) * array5[num15 + 15] / num11;
			}
		}
		double num16 = progress[0];
		for (int num17 = 0; num17 < count; num17++)
		{
			progress[num17] = Math.Max(0.0, progress[num17] - num16);
		}
		double Get(int i)
		{
			if (i >= 0)
			{
				return inverse[Math.Min(i, count - 1)];
			}
			return inverse[0] + (double)i * (inverse[1] - inverse[0]);
		}
	}

	public Vec At(double physicalTime)
	{
		double num = physicalTime / dt;
		int lo = (int)num;
		double num2 = num - (double)lo;
		double num3 = (P(-1) * Math.Pow(1.0 - num2, 3.0) + P(0) * (3.0 * num2 * num2 * num2 - 6.0 * num2 * num2 + 4.0) + P(1) * (-3.0 * num2 * num2 * num2 + 3.0 * num2 * num2 + 3.0 * num2 + 1.0) + P(2) * num2 * num2 * num2) / 6.0;
		lo = (int)num3;
		num2 = num3 - (double)lo;
		return (V(-1) * Math.Pow(1.0 - num2, 3.0) + V(0) * (3.0 * num2 * num2 * num2 - 6.0 * num2 * num2 + 4.0) + V(1) * (-3.0 * num2 * num2 * num2 + 3.0 * num2 * num2 + 3.0 * num2 + 1.0) + V(2) * (num2 * num2 * num2)) / 6.0;
		double P(int offset)
		{
			return progress[Math.Clamp(lo + offset, 0, progress.Length - 1)];
		}
		Vec V(int offset)
		{
			return path[Math.Clamp(lo + offset, 0, path.Length - 1)];
		}
	}
}
