using System;

namespace Autosu.Core;

/// <summary>
/// Random press delay. The customer needs the early and the late side to be
/// separately settable, so the window carries one limit per side: EarlyMsReal and
/// LateMsReal below zero mean "not configured", which keeps every existing caller
/// (and every saved workspace) behaving exactly like 2.0.24 with one shared
/// MaximumMsReal.
/// </summary>
public sealed record KeysOnlyJitter(double MaximumMsReal, int Seed, KeysOnlyJitterDirection Direction = KeysOnlyJitterDirection.Late, KeysOnlyJitterShape Shape = KeysOnlyJitterShape.Uniform, double PeakMsReal = 0.0, double EarlyMsReal = -1.0, double LateMsReal = -1.0)
{
	public double EarlyLimit => (EarlyMsReal >= 0.0) ? EarlyMsReal : MaximumMsReal;

	public double LateLimit => (LateMsReal >= 0.0) ? LateMsReal : MaximumMsReal;

	public bool Early => Direction == KeysOnlyJitterDirection.Early;

	public bool Both => Direction == KeysOnlyJitterDirection.Both;

	public bool MayPressEarly
	{
		get
		{
			KeysOnlyJitterDirection direction = Direction;
			if ((uint)(direction - 1) <= 1u)
			{
				return true;
			}
			return false;
		}
	}

	public (double Low, double High) Window => Direction switch
	{
		KeysOnlyJitterDirection.Early => (Low: 0.0 - EarlyLimit, High: 0.0), 
		KeysOnlyJitterDirection.Both => (Low: 0.0 - EarlyLimit, High: LateLimit), 
		_ => (Low: 0.0, High: LateLimit), 
	};

	/// <summary>
	/// Draws one signed offset from a single law over the whole window and returns it as
	/// (magnitude, early). The window is [Low, High] from <see cref="Interval"/> and the apex sits
	/// at <see cref="PeakMsReal"/> clamped into it, so the density is one triangle that falls
	/// monotonically towards both ends - the same shape 2.0.21 had with a single shared limit.
	/// Sampling each side separately (2.0.25 - 2.0.33) normalized the two halves independently,
	/// which lifted the density near zero and made the late side taller than the apex.
	/// </summary>
	public static (double Magnitude, bool Early) Draw(Random random, KeysOnlyJitter jitter, bool head)
	{
		(double low, double high) = Interval(jitter);
		double span = high - low;
		if (!(span > 0.0))
		{
			return (Magnitude: 0.0, Early: false);
		}
		double peak = double.IsFinite(jitter.PeakMsReal) ? jitter.PeakMsReal : 0.0;
		double mode = Math.Clamp(peak, low, high);
		double offset = (jitter.Shape == KeysOnlyJitterShape.Uniform) ? (low + random.NextDouble() * span) : TriangularWait.Sample(random.NextDouble(), low, high, mode);
		if (offset == 0.0)
		{
			return (Magnitude: 0.0, Early: false);
		}
		return (Magnitude: Math.Abs(offset), Early: offset < 0.0 && head);
	}

	private static (double Low, double High) Interval(KeysOnlyJitter jitter)
	{
		return jitter.Direction switch
		{
			KeysOnlyJitterDirection.Early => (Low: 0.0 - jitter.EarlyLimit, High: 0.0),
			KeysOnlyJitterDirection.Both => (Low: 0.0 - jitter.EarlyLimit, High: jitter.LateLimit),
			_ => (Low: 0.0, High: jitter.LateLimit),
		};
	}

	public void Validate()
	{
		ValidateLimit(EarlyLimit, "随机延迟提前上限必须介于 0 与 1000 毫秒。");
		ValidateLimit(LateLimit, "随机延迟延后上限必须介于 0 与 1000 毫秒。");
		KeysOnlyJitterDirection direction = Direction;
		if ((uint)direction > 2u)
		{
			throw new ArgumentException("随机延迟方向无效。");
		}
		KeysOnlyJitterShape shape = Shape;
		if ((uint)shape > 1u)
		{
			throw new ArgumentException("随机延迟分布无效。");
		}
		if (!double.IsFinite(PeakMsReal) || PeakMsReal < -1000.0 || PeakMsReal > 1000.0)
		{
			throw new ArgumentException("随机延迟峰值必须介于 -1000 与 1000 毫秒。");
		}
	}

	internal static void ValidateLimit(double value, string message)
	{
		if (!double.IsFinite(value) || value < 0.0 || value > 1000.0)
		{
			throw new ArgumentException(message);
		}
	}
}
