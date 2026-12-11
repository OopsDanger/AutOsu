using System;
using System.Text.Json;

namespace Autosu.Core;

public sealed record LazerTelemetry(string Version, int? NativeMode, bool? Converted, bool? RawInput, double? Sensitivity, double? Rate, int? ModBits, bool ModsArrayKnown, bool SupportedMods, bool LayoutReady, long? LayoutReadAt, string DirectBeatmap, string BeatmapFolder, string BeatmapFile)
{
	public bool? PlayerActive { get; set; }

	public LazerPlayfield? Playfield { get; set; }

	public string SceneStatus { get; set; } = "";


	public LazerComponents? Components { get; set; }

	public bool? ModSearchStartsActive { get; set; }

	public LazerNavigation? Navigation { get; set; }

	public LazerPauseStatus? PauseStatus { get; set; }

	public static GameClientKind Client(JsonElement root)
	{
		string text = Text(root, "client").ToLowerInvariant();
		if (!(text == "stable"))
		{
			if (text == "lazer")
			{
				return GameClientKind.Lazer;
			}
			return GameClientKind.Unknown;
		}
		return GameClientKind.Stable;
	}

	public static LazerTelemetry Parse(JsonElement root)
	{
		string text = ((Num(root, "state", "number") == 7.0) ? "resultsScreen" : "play");
		JsonElement array = Get(root, text, "mods", "array");
		bool flag = array.ValueKind == JsonValueKind.Array;
		ClientModState clientModState = ClientModState.ParseLazer(array, Num(root, text, "mods", "rate"));
		bool supported = clientModState.Supported;
		string version = Text(root, "settings", "client", "version");
		int? nativeMode = Int(root, "beatmap", "mode", "number");
		bool? converted = Bool(root, "beatmap", "isConvert");
		bool? rawInput = Bool(root, "settings", "mouse", "rawInput");
		double? sensitivity = Num(root, "settings", "mouse", "sensitivity");
		double? rate = Num(root, text, "mods", "rate");
		int? modBits = (flag ? new int?((int)clientModState.Value) : null);
		bool valueOrDefault = Bool(root, "settings", "resolution", "layoutReady").GetValueOrDefault();
		double? num = Num(root, "settings", "resolution", "layoutReadAt");
		long? layoutReadAt;
		if (num.HasValue)
		{
			double valueOrDefault2 = num.GetValueOrDefault();
			layoutReadAt = (long)valueOrDefault2;
		}
		else
		{
			layoutReadAt = null;
		}
		LazerTelemetry lazerTelemetry = new LazerTelemetry(version, nativeMode, converted, rawInput, sensitivity, rate, modBits, flag, supported, valueOrDefault, layoutReadAt, Text(root, "directPath", "beatmapFile"), Text(root, "folders", "beatmap"), Text(root, "files", "beatmap"));
		lazerTelemetry.PlayerActive = Bool(root, "settings", "client", "playerActive");
		lazerTelemetry.PauseStatus = ParsePause(root);
		lazerTelemetry.Playfield = ParsePlayfield(root);
		lazerTelemetry.SceneStatus = Text(root, "settings", "resolution", "lazerSceneStatus");
		lazerTelemetry.Navigation = new LazerNavigation(Int(root, "settings", "resolution", "lazerNavigation", "schema").GetValueOrDefault(), (long)Num(root, "settings", "resolution", "lazerNavigation", "readAt").GetValueOrDefault(), Bool(root, "settings", "resolution", "lazerNavigation", "modsVisible"), Bool(root, "settings", "resolution", "lazerNavigation", "searchFocused"));
		lazerTelemetry.ModSearchStartsActive = Bool(root, "settings", "resolution", "modSearchStartsActive");
		lazerTelemetry.Components = new LazerComponents(Int(root, text, "hits", "sliderEndHits"), Int(root, text, "hits", "smallTickHits"), Int(root, text, "hits", "largeTickHits"))
		{
			LargeTickMisses = Int(root, text, "hits", "largeTickMisses"),
			SmallTickMisses = Int(root, text, "hits", "smallTickMisses"),
			MaximumSliderEnds = Int(root, text, "hits", "maximumSliderEnds"),
			MaximumLargeTicks = Int(root, text, "hits", "maximumLargeTicks"),
			MaximumSmallTicks = Int(root, text, "hits", "maximumSmallTicks")
		};
		return lazerTelemetry;
	}

	private static LazerPauseStatus ParsePause(JsonElement root)
	{
		JsonElement e = Get(root, "settings", "resolution", "lazerResume");
		return new LazerPauseStatus(Int(e, "schema").GetValueOrDefault(), (long)Num(e, "readAt").GetValueOrDefault(), Bool(e, "pending"), Bool(e, "pauseVisible"), Text(e, "status"));
	}

	private static LazerPlayfield? ParsePlayfield(JsonElement root)
	{
		JsonElement e = Get(root, "settings", "resolution", "lazerPlayfield");
		if (Int(e, "schema").GetValueOrDefault() == 1)
		{
			double? num = Num(e, "left");
			if (num.HasValue)
			{
				double valueOrDefault = num.GetValueOrDefault();
				num = Num(e, "top");
				if (num.HasValue)
				{
					double valueOrDefault2 = num.GetValueOrDefault();
					num = Num(e, "width");
					if (num.HasValue)
					{
						double valueOrDefault3 = num.GetValueOrDefault();
						num = Num(e, "height");
						if (num.HasValue)
						{
							double valueOrDefault4 = num.GetValueOrDefault();
							num = Num(e, "readAt");
							if (num.HasValue)
							{
								double valueOrDefault5 = num.GetValueOrDefault();
								LazerPlayfield lazerPlayfield = new LazerPlayfield(valueOrDefault, valueOrDefault2, valueOrDefault3, valueOrDefault4, (long)valueOrDefault5, Text(e, "source"));
								lazerPlayfield.RootWidth = Num(e, "rootWidth").GetValueOrDefault(double.NaN);
								lazerPlayfield.RootHeight = Num(e, "rootHeight").GetValueOrDefault(double.NaN);
								return lazerPlayfield;
							}
						}
					}
				}
			}
		}
		return null;
	}

	private static JsonElement Get(JsonElement e, params string[] path)
	{
		foreach (string propertyName in path)
		{
			if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(propertyName, out e))
			{
				return default(JsonElement);
			}
		}
		return e;
	}

	private static string Text(JsonElement e, params string[] p)
	{
		JsonElement jsonElement = Get(e, p);
		if (jsonElement.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return jsonElement.GetString() ?? "";
	}

	private static double? Num(JsonElement e, params string[] p)
	{
		JsonElement jsonElement = Get(e, p);
		if (jsonElement.ValueKind != JsonValueKind.Number || !jsonElement.TryGetDouble(out var value) || !double.IsFinite(value))
		{
			return null;
		}
		return value;
	}

	private static int? Int(JsonElement e, params string[] p)
	{
		double? num = Num(e, p);
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault >= -2147483648.0 && valueOrDefault <= 2147483647.0 && valueOrDefault == Math.Truncate(valueOrDefault))
			{
				return (int)valueOrDefault;
			}
		}
		return null;
	}

	private static bool? Bool(JsonElement e, params string[] p)
	{
		return Get(e, p).ValueKind switch
		{
			JsonValueKind.True => true, 
			JsonValueKind.False => false, 
			_ => null, 
		};
	}
}
