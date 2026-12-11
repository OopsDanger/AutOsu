using System;

namespace Autosu.Core;

public static class ResultIdentity
{
	public const int TouchDeviceFlag = 4;

	public static bool Matches(GameSnapshot result, string hash, Mods requested)
	{
		if (result.State != 7 || string.IsNullOrEmpty(hash) || !string.Equals(result.Hash, hash, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		try
		{
			return ModRules.Normalize(result.Mods & (Mods)(-5)) == ModRules.Normalize(requested);
		}
		catch (ArgumentException)
		{
			return false;
		}
	}
}
