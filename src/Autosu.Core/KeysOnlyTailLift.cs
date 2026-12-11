using System;

namespace Autosu.Core;

/// <summary>
/// Slider tail release offset. MaximumMsReal keeps its 2.0.21 meaning (how early the
/// key may be lifted); LateMsReal is the new "延迟抬起" window, where the key is held
/// a little past the tail. Sample returns a signed millisecond offset: negative is
/// early, positive is late, and 0 keeps 2.0.21 behaviour when nothing is configured.
/// </summary>
public sealed record KeysOnlyTailLift(double MaximumMsReal, int Seed, double LateMsReal = 0.0, KeysOnlyJitterDirection Direction = KeysOnlyJitterDirection.Early)
{
	public double EarlyLimit => MaximumMsReal;

	public double LateLimit => LateMsReal;

	public double Sample(Random random)
	{
		bool canEarly = (Direction == KeysOnlyJitterDirection.Early || Direction == KeysOnlyJitterDirection.Both) && EarlyLimit > 0.0;
		bool canLate = (Direction == KeysOnlyJitterDirection.Late || Direction == KeysOnlyJitterDirection.Both) && LateLimit > 0.0;
		if (!canEarly && !canLate)
		{
			return 0.0;
		}
		bool late = canLate && (!canEarly || random.NextDouble() < LateLimit / (EarlyLimit + LateLimit));
		return late ? (random.NextDouble() * LateLimit) : (0.0 - random.NextDouble() * EarlyLimit);
	}

	public void Validate()
	{
		KeysOnlyJitter.ValidateLimit(EarlyLimit, "尾部提前上限必须介于 0 与 1000 毫秒。");
		KeysOnlyJitter.ValidateLimit(LateLimit, "尾部延迟抬起上限必须介于 0 与 1000 毫秒。");
		KeysOnlyJitterDirection direction = Direction;
		if ((uint)direction > 2u)
		{
			throw new ArgumentException("尾部抬起方向无效。");
		}
	}
}
