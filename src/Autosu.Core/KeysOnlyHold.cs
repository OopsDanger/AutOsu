using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed record KeysOnlyHold(double MaximumMsReal, int Seed, double PeakMsReal = 20.0)
{
	public const double MinimumMsReal = 20.0;

	public double Sample(Random random)
	{
		return TriangularWait.Sample(random.NextDouble(), 20.0, MaximumMsReal, PeakMsReal);
	}

	public void Validate()
	{
		bool flag = !double.IsFinite(MaximumMsReal);
		if (!flag)
		{
			double maximumMsReal = MaximumMsReal;
			bool flag2 = ((maximumMsReal < 20.0 || maximumMsReal > 1000.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("按住时长上限必须介于 20 与 1000 毫秒。");
		}
		flag = !double.IsFinite(PeakMsReal);
		if (!flag)
		{
			double maximumMsReal = PeakMsReal;
			bool flag2 = ((maximumMsReal < -1000.0 || maximumMsReal > 1000.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("按住峰值必须介于 -1000 与 1000 毫秒。");
		}
	}

	[CompilerGenerated]
	private KeysOnlyHold(KeysOnlyHold original)
	{
		MaximumMsReal = original.MaximumMsReal;
		Seed = original.Seed;
		PeakMsReal = original.PeakMsReal;
	}
}
