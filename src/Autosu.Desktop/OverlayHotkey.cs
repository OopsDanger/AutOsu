using System;
using System.Diagnostics;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class OverlayHotkey
{
	private bool held;

	public static bool Eligible(GameSnapshot s, bool connected, int? gameProcessId, long now)
	{
		if (connected && gameProcessId.HasValue && gameProcessId.GetValueOrDefault() > 0 && s.ProcessId == gameProcessId && s.State == 2 && s.Mode == 0 && s.Received > 0 && now >= s.Received)
		{
			return (double)(now - s.Received) / (double)Stopwatch.Frequency <= 1.0;
		}
		return false;
	}

	public bool Poll(bool down, bool foreground, bool enabled, bool conflict)
	{
		bool num = down && !held;
		held = down;
		if (num && foreground && enabled)
		{
			return !conflict;
		}
		return false;
	}

	public static bool Conflicts(string k1, string k2)
	{
		if (!Delete(k1))
		{
			return Delete(k2);
		}
		return true;
	}

	private static bool Delete(string key)
	{
		if (key.Length < 2)
		{
			return false;
		}
		if (!key.Equals("DEL", StringComparison.OrdinalIgnoreCase))
		{
			return key.Equals("DELETE", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}
}
