using System;

namespace Autosu.Core;

public static class HitKeyPolicy
{
	public static bool SingleKey(this HitKeyUsage usage)
	{
		return usage != HitKeyUsage.Alternate;
	}

	public static int ForcedSide(this HitKeyUsage usage)
	{
		return usage switch
		{
			HitKeyUsage.FirstOnly => 0, 
			HitKeyUsage.SecondOnly => 1, 
			_ => -1, 
		};
	}

	public static bool IsValidUsage(this HitKeyUsage usage)
	{
		if ((uint)usage <= 2u)
		{
			return true;
		}
		return false;
	}

	public static HitKeyUsage Validate(this HitKeyUsage usage)
	{
		if (!usage.IsValidUsage())
		{
			throw new ArgumentException("击打键用法无效。");
		}
		return usage;
	}
}
