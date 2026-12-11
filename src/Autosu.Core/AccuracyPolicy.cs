using System;

namespace Autosu.Core;

public sealed record AccuracyPolicy(bool Randomize = false, double Minimum = 85.0, double Maximum = 95.0)
{
	public void Validate()
	{
		if (!double.IsFinite(Minimum) || !double.IsFinite(Maximum) || Minimum < 0.0 || Maximum > 100.0 || Minimum > Maximum || Math.Abs(Minimum * 10.0 - Math.Round(Minimum * 10.0)) > 1E-07 || Math.Abs(Maximum * 10.0 - Math.Round(Maximum * 10.0)) > 1E-07)
		{
			throw new ArgumentException("准确度区间必须为 0–100、下限不大于上限，步长为 0.1。");
		}
	}

	public double Draw(Random random, double? previous)
	{
		Validate();
		int num = (int)Math.Round(Minimum * 10.0);
		int num2 = (int)Math.Round(Maximum * 10.0);
		int? obj;
		if (previous.HasValue)
		{
			double valueOrDefault = previous.GetValueOrDefault();
			if (valueOrDefault >= Minimum && valueOrDefault <= Maximum)
			{
				obj = (int)Math.Round(valueOrDefault * 10.0);
				goto IL_0078;
			}
		}
		obj = null;
		goto IL_0078;
		IL_0078:
		int? num3 = obj;
		int num4 = num2 - num + 1;
		if (num4 == 1)
		{
			return (double)num / 10.0;
		}
		int num5 = random.Next(num4 - (num3.HasValue ? 1 : 0)) + num;
		if (num3.HasValue && num5 >= num3.Value)
		{
			num5++;
		}
		return (double)num5 / 10.0;
	}
}
