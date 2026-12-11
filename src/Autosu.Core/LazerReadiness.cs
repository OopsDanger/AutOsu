using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public static class LazerReadiness
{
	public static IReadOnlyList<string> Check(GameSnapshot s, bool songSelect, long nowUnixMs, bool requireScene = true, bool customKeys = false)
	{
		List<string> list = new List<string>();
		LazerTelemetry lazer = s.Lazer;
		if (s.Client != GameClientKind.Lazer)
		{
			list.Add("client-not-lazer");
		}
		if (s.State != (songSelect ? 5 : 2) && (songSelect || s.State != 7))
		{
			list.Add("unexpected-game-state");
		}
		if (s.Hash.Length != 32 || s.Hash.Any((char c) => !Uri.IsHexDigit(c)))
		{
			list.Add("beatmap-md5-unavailable");
		}
		if (!s.LiveTime.HasValue)
		{
			list.Add("song-clock-unavailable");
		}
		if (s.Mode != 0 || (object)lazer == null || lazer.NativeMode != 0 || (object)lazer == null || lazer.Converted != false)
		{
			list.Add("native-standard-unconfirmed");
		}
		if ((object)lazer == null)
		{
			return list.Concat(new _003C_003Ez__ReadOnlySingleElementList<string>("lazer-capabilities-unavailable")).ToArray();
		}
		if (lazer.Version != "2026.1117.0")
		{
			list.Add("client-version-unsupported");
		}
		if (string.IsNullOrWhiteSpace(lazer.Version))
		{
			list.Add("client-version-unavailable");
		}
		if (lazer.ModBits.GetValueOrDefault() != 1 || !lazer.ModsArrayKnown || !lazer.SupportedMods)
		{
			list.Add("nf-only-required");
		}
		double? rate = lazer.Rate;
		if (rate.HasValue)
		{
			double valueOrDefault = rate.GetValueOrDefault();
			if (!(Math.Abs(valueOrDefault - 1.0) > 1E-06))
			{
				goto IL_01c8;
			}
		}
		list.Add("default-rate-unconfirmed");
		goto IL_01c8;
		IL_02a2:
		if (!s.Paused.HasValue)
		{
			list.Add("pause-state-unavailable");
		}
		if (requireScene)
		{
			if (lazer.LayoutReady)
			{
				long? layoutReadAt = lazer.LayoutReadAt;
				if (layoutReadAt.HasValue && layoutReadAt.GetValueOrDefault() > 0 && Math.Abs(nowUnixMs - lazer.LayoutReadAt.Value) <= 1500)
				{
					DisplaySettings? display = s.Display;
					if ((object)display != null && display.Schema == 1)
					{
						goto IL_0328;
					}
				}
			}
			list.Add("lazer-layout-unavailable-or-stale");
		}
		goto IL_0328;
		IL_0328:
		if (requireScene)
		{
			LazerPlayfield? playfield = lazer.Playfield;
			if ((object)playfield == null || !playfield.Fresh(nowUnixMs))
			{
				list.Add("lazer-gameplay-transform-unavailable");
			}
		}
		if (!(s.Display?.Fullscreen).HasValue)
		{
			list.Add("window-mode-unavailable");
		}
		return list;
		IL_01c8:
		if (!customKeys && requireScene && (string.IsNullOrWhiteSpace(s.K1) || string.IsNullOrWhiteSpace(s.K2)))
		{
			list.Add("hit-keybinds-unavailable");
		}
		else if (!customKeys && requireScene && s.K1.Equals(s.K2, StringComparison.OrdinalIgnoreCase))
		{
			list.Add("hit-keys-identical");
		}
		if (lazer.RawInput != false)
		{
			list.Add(lazer.RawInput.GetValueOrDefault() ? "raw-input-enabled" : "raw-input-unavailable");
		}
		rate = lazer.Sensitivity;
		if (rate.HasValue)
		{
			double valueOrDefault2 = rate.GetValueOrDefault();
			if (!(Math.Abs(valueOrDefault2 - 1.0) > 0.001))
			{
				goto IL_02a2;
			}
		}
		list.Add("sensitivity-one-unconfirmed");
		goto IL_02a2;
	}

	public static IReadOnlyList<string> Expected(GameSnapshot s, Mods expected, ControlMode control, bool songSelect, long now, bool requireScene = true, bool customKeys = false)
	{
		List<string> list = Check(s, songSelect, now, requireScene, customKeys).Where(delegate(string x)
		{
			bool flag = ((x == "nf-only-required" || x == "default-rate-unconfirmed") ? true : false);
			return !flag;
		}).ToList();
		LazerTelemetry lazer = s.Lazer;
		if ((object)lazer == null || !lazer.ModsArrayKnown || !lazer.SupportedMods || lazer.ModBits != (int?)ModRules.Normalize(expected) || lazer.Rate != ModRules.Rate(expected))
		{
			list.Add("mods-or-rate-unconfirmed");
		}
		bool num = ExecutionPolicy.SoftwareInput(expected);
		if (num && s.TabletEnabled.GetValueOrDefault() && s.TabletConnected != false)
		{
			list.Add("lazer-tablet-handler-enabled-disable-in-settings-input");
		}
		if (!num)
		{
			list.RemoveAll(delegate(string x)
			{
				switch (x)
				{
				case "raw-input-enabled":
				case "raw-input-unavailable":
				case "sensitivity-one-unconfirmed":
					return true;
				default:
					return false;
				}
			});
		}
		if (!num)
		{
			list.RemoveAll(delegate(string x)
			{
				switch (x)
				{
				case "lazer-gameplay-transform-unavailable":
				case "lazer-layout-unavailable-or-stale":
				case "hit-keybinds-unavailable":
				case "hit-keys-identical":
					return true;
				default:
					return false;
				}
			});
		}
		ExecutionPolicy.Validate(control, expected);
		return list;
	}

	public static void RequireSameIdentity(GameSnapshot s, string hash, string version, Mods expectedMods = Mods.NF)
	{
		if (s.Client != GameClientKind.Lazer || s.Lazer?.Version != version || !s.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase) || s.Lazer.ModBits != (int?)ModRules.Normalize(expectedMods) || s.Lazer.Rate != ModRules.Rate(expectedMods) || !s.Lazer.SupportedMods)
		{
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(73, 6);
			defaultInterpolatedStringHandler.AppendLiteral("Lazer identity changed: client=");
			defaultInterpolatedStringHandler.AppendFormatted(s.Client != GameClientKind.Lazer);
			defaultInterpolatedStringHandler.AppendLiteral("; version=");
			defaultInterpolatedStringHandler.AppendFormatted(s.Lazer?.Version != version);
			defaultInterpolatedStringHandler.AppendLiteral("; map=");
			defaultInterpolatedStringHandler.AppendFormatted(!s.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase));
			defaultInterpolatedStringHandler.AppendLiteral("; mods=");
			defaultInterpolatedStringHandler.AppendFormatted(s.Lazer?.ModBits != (int?)ModRules.Normalize(expectedMods));
			defaultInterpolatedStringHandler.AppendLiteral("; rate=");
			defaultInterpolatedStringHandler.AppendFormatted(s.Lazer?.Rate != ModRules.Rate(expectedMods));
			defaultInterpolatedStringHandler.AppendLiteral("; settings=");
			LazerTelemetry? lazer = s.Lazer;
			defaultInterpolatedStringHandler.AppendFormatted((object)lazer == null || !lazer.SupportedMods);
			defaultInterpolatedStringHandler.AppendLiteral(".");
			throw new InvalidOperationException(defaultInterpolatedStringHandler.ToStringAndClear());
		}
	}
}
