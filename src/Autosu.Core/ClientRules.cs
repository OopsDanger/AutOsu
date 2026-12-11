using System;

namespace Autosu.Core;

public static class ClientRules
{
	public const string TestedLazerVersion = "2026.1117.0";

	public static Mods EffectiveMods(Mods mods, GameClientKind client)
	{
		if (client != GameClientKind.Lazer)
		{
			return ModRules.Normalize(mods);
		}
		return ModRules.Normalize(mods) & ~Mods.ScoreV2;
	}

	public static Beatmap Read(string path, Mods mods, GameClientKind client)
	{
		if (client == GameClientKind.Unknown)
		{
			throw new ArgumentException("客户端类型尚未确认。");
		}
		Beatmap beatmap = BeatmapReader.Read(path, mods);
		beatmap.Client = client;
		return beatmap;
	}

	public static double SliderTail(Beatmap map, HitObject o)
	{
		if (map.Client != GameClientKind.Lazer)
		{
			return JudgementRules.SliderTailTime(o);
		}
		return o.End - 0.5;
	}

	public static double MaximumAccuracyPoints(Beatmap map, HitObject o)
	{
		if (o.Kind != ObjectKind.Slider || o.SpanDuration <= 0.0)
		{
			return 300.0;
		}
		SliderTickPlan sliderTickPlan = SliderTickPlan.For(map, o);
		if (map.Client != GameClientKind.Lazer)
		{
			return 300.0;
		}
		return 450 + 30 * (sliderTickPlan.TicksPerSpan * sliderTickPlan.Spans + Math.Max(0, sliderTickPlan.Spans - 1));
	}

	public static bool SliderHeadAccuracy(Beatmap map, Mods mods)
	{
		if (map.Client != GameClientKind.Lazer)
		{
			return mods.HasFlag(Mods.ScoreV2);
		}
		return true;
	}

	public static double Window(Beatmap map, int value)
	{
		return Window(map.OD, value, map.Client);
	}

	public static double Window(double od, int value, GameClientKind client)
	{
		double num = value switch
		{
			300 => 80.0 - 6.0 * od, 
			100 => 140.0 - 8.0 * od, 
			50 => 200.0 - 10.0 * od, 
			_ => throw new ArgumentException("Unknown judgement."), 
		};
		if (client != GameClientKind.Lazer)
		{
			return Math.Round(num);
		}
		return Math.Floor(num) - 0.5;
	}

	public static int Timing(double error, Beatmap map)
	{
		error = Math.Abs(error);
		if (!(error < Window(map, 300)))
		{
			if (!(error < Window(map, 100)))
			{
				if (!(error < Window(map, 50)))
				{
					return 0;
				}
				return 50;
			}
			return 100;
		}
		return 300;
	}
}
