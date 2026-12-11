using System;

namespace Autosu.Core;

public sealed class OpeningApproach
{
	private readonly Vec from;

	private readonly Vec to;

	public double DurationMs { get; }

	public OpeningApproach(Vec from, Vec to, HumanProfile? profile)
	{
		if (!from.IsFinite || !to.IsFinite)
		{
			throw new ArgumentException("Invalid opening cursor.");
		}
		this.from = from;
		this.to = to;
		if ((object)profile == null)
		{
			DurationMs = 0.0;
			return;
		}
		if (profile.MaxSpeed <= 0.0 || profile.MaxAcceleration <= 0.0 || profile.MaxJerk <= 0.0)
		{
			throw new ArgumentException("Invalid opening motion limits.");
		}
		double num = ((profile.TravelMaxSpeed > 0.0) ? Math.Min(profile.MaxSpeed, profile.TravelMaxSpeed) : profile.MaxSpeed);
		double num2 = ((profile.TravelMaxAcceleration > 0.0) ? Math.Min(profile.MaxAcceleration, profile.TravelMaxAcceleration) : profile.MaxAcceleration);
		double num3 = Vec.Distance(from, to);
		DurationMs = 1000.0 * Math.Max(0.012, Math.Max(1.875 * num3 / (num * 0.7), Math.Max(Math.Sqrt(5.774 * num3 / (num2 * 0.5)), Math.Cbrt(60.0 * num3 / (profile.MaxJerk * 0.8)))));
	}

	public Vec At(double realMs)
	{
		if (!double.IsFinite(realMs))
		{
			throw new ArgumentException("Invalid opening time.");
		}
		if (DurationMs == 0.0)
		{
			return to;
		}
		double num = Math.Clamp(realMs / DurationMs, 0.0, 1.0);
		double t = num * num * num * (10.0 + num * (-15.0 + 6.0 * num));
		return Vec.Lerp(from, to, t);
	}
}
