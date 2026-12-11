using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Autosu.Core;

public static class BeatmapReader
{
	public static Beatmap Read(string path, Mods mods = Mods.None)
	{
		mods = ModRules.Normalize(mods);
		byte[] array = File.ReadAllBytes(path);
		Beatmap beatmap = new Beatmap
		{
			FilePath = Path.GetFullPath(path),
			Hash = Convert.ToHexString(MD5.HashData(array)).ToLowerInvariant()
		};
		UTF8Encoding uTF8Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
		string @string;
		try
		{
			@string = uTF8Encoding.GetString(array);
		}
		catch (DecoderFallbackException)
		{
			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
			@string = Encoding.GetEncoding(932).GetString(array);
		}
		string text = "";
		List<string[]> list = new List<string[]>();
		bool flag = false;
		string[] array2 = @string.Split('\n');
		for (int i = 0; i < array2.Length; i++)
		{
			string text2 = array2[i].Trim().TrimStart('\ufeff');
			if (text2.Length == 0 || text2.StartsWith("//"))
			{
				continue;
			}
			if (text2.StartsWith("osu file format v"))
			{
				string text3 = text2;
				beatmap.FormatVersion = int.Parse(text3.Substring(17, text3.Length - 17));
				continue;
			}
			if (text2.StartsWith('['))
			{
				text = text2;
				continue;
			}
			switch (text)
			{
			case "[HitObjects]":
				list.Add(text2.Split(','));
				continue;
			case "[TimingPoints]":
			{
				string[] array4 = text2.Split(',');
				double num = Beatmap.Number(array4[1]);
				beatmap.Timing.Add(new TimingPoint(Beatmap.Number(array4[0]), num, (array4.Length < 7) ? (num > 0.0) : (array4[6] == "1")));
				continue;
			}
			case "[Events]":
				if (text2.StartsWith("2,"))
				{
					string[] array3 = text2.Split(',');
					beatmap.Breaks.Add(new BreakPeriod(Beatmap.Number(array3[1]), Beatmap.Number(array3[2])));
					continue;
				}
				break;
			}
			int num2 = text2.IndexOf(':');
			if (num2 >= 0)
			{
				string text4 = text2.Substring(0, num2).Trim();
				string text3 = text2;
				int num3 = num2 + 1;
				string text5 = text3.Substring(num3, text3.Length - num3).Trim();
				switch (text4)
				{
				case "Title":
					beatmap.Title = text5;
					break;
				case "Artist":
					beatmap.Artist = text5;
					break;
				case "Creator":
					beatmap.Creator = text5;
					break;
				case "Version":
					beatmap.Difficulty = text5;
					break;
				case "Mode":
					beatmap.Mode = int.Parse(text5);
					break;
				case "CircleSize":
					beatmap.CS = Beatmap.Number(text5);
					break;
				case "OverallDifficulty":
					beatmap.OD = Beatmap.Number(text5);
					break;
				case "ApproachRate":
					beatmap.AR = Beatmap.Number(text5);
					flag = true;
					break;
				case "SliderMultiplier":
					beatmap.SliderMultiplier = Beatmap.Number(text5);
					break;
				case "SliderTickRate":
					beatmap.TickRate = Beatmap.Number(text5);
					break;
				case "StackLeniency":
					beatmap.StackLeniency = Beatmap.Number(text5);
					break;
				}
			}
		}
		if (!flag)
		{
			beatmap.AR = beatmap.OD;
		}
		if (beatmap.Mode != 0)
		{
			throw new NotSupportedException("当前版本只支持 osu!standard。");
		}
		if (beatmap.SliderMultiplier <= 0.0)
		{
			throw new FormatException("SliderMultiplier must be positive.");
		}
		TimingPoint[] collection = beatmap.Timing.OrderBy((TimingPoint t) => t.Time).ToArray();
		beatmap.Timing.Clear();
		beatmap.Timing.AddRange(collection);
		foreach (string[] item in list)
		{
			int num4 = int.Parse(item[3]);
			Vec vec = new Vec(Beatmap.Number(item[0]), Beatmap.Number(item[1]));
			double num5 = Beatmap.Number(item[2]);
			if (beatmap.FormatVersion < 5)
			{
				num5 += 24.0;
			}
			HitObject hitObject = new HitObject
			{
				Index = beatmap.Objects.Count,
				Position = vec,
				Start = num5,
				End = num5
			};
			if (((uint)num4 & 2u) != 0)
			{
				hitObject.Kind = ObjectKind.Slider;
				string[] array5 = item[5].Split('|');
				List<Vec> list2 = new List<Vec>
				{
					new Vec(0.0, 0.0)
				};
				foreach (string item2 in array5.Skip(1))
				{
					string[] array6 = item2.Split(':');
					list2.Add(new Vec(Beatmap.Number(array6[0]), Beatmap.Number(array6[1])) - vec);
				}
				if (list2.Count == 1)
				{
					list2.Add(new Vec(0.0, 0.0));
				}
				hitObject.Path = new SliderPath(array5[0][0], list2, Beatmap.Number(item[7]));
				hitObject.Spans = int.Parse(item[6]);
				if (hitObject.Spans <= 0)
				{
					throw new FormatException("Slider spans must be positive.");
				}
				double num6 = 500.0;
				double num7 = 1.0;
				foreach (TimingPoint item3 in beatmap.Timing)
				{
					if (item3.Time > num5)
					{
						break;
					}
					if (item3.Uninherited && item3.BeatLength > 0.0)
					{
						num6 = item3.BeatLength;
						num7 = 1.0;
					}
					else if (!item3.Uninherited && item3.BeatLength < 0.0)
					{
						num7 = Math.Clamp(-100.0 / item3.BeatLength, 0.1, 10.0);
					}
				}
				hitObject.End = num5 + hitObject.Path.Length / (100.0 * beatmap.SliderMultiplier * num7) * num6 * (double)hitObject.Spans;
			}
			else if (((uint)num4 & 8u) != 0)
			{
				hitObject.Kind = ObjectKind.Spinner;
				hitObject.End = Beatmap.Number(item[5]) + (double)((beatmap.FormatVersion < 5) ? 24 : 0);
			}
			else if ((num4 & 1) == 0)
			{
				throw new NotSupportedException("Unsupported hit object.");
			}
			beatmap.Objects.Add(hitObject);
		}
		if (beatmap.Objects.Count == 0)
		{
			throw new FormatException("谱面没有击打对象。");
		}
		if (!beatmap.Objects.SequenceEqual(beatmap.Objects.OrderBy((HitObject o) => o.Start)))
		{
			throw new FormatException("Hit objects are not in chronological order.");
		}
		if (mods.HasFlag(Mods.EZ))
		{
			beatmap.CS *= 0.5;
			beatmap.OD *= 0.5;
			beatmap.AR *= 0.5;
		}
		if (mods.HasFlag(Mods.HR))
		{
			beatmap.CS = Math.Min(10.0, beatmap.CS * 1.3);
			beatmap.OD = Math.Min(10.0, beatmap.OD * 1.4);
			beatmap.AR = Math.Min(10.0, beatmap.AR * 1.4);
		}
		ApplyStacking(beatmap);
		if (mods.HasFlag(Mods.HR))
		{
			foreach (HitObject @object in beatmap.Objects)
			{
				@object.Position = new Vec(@object.Position.X, 384.0 - @object.Position.Y);
				if (@object.Path != null)
				{
					@object.Path = new SliderPath('L', @object.Path.Points.Select((Vec p) => new Vec(p.X, 0.0 - p.Y)).ToArray(), @object.Path.Length);
				}
			}
		}
		return beatmap;
	}

	private static void ApplyStacking(Beatmap map)
	{
		Beatmap map2 = map;
		double num = ((map2.AR < 5.0) ? (1800.0 - 120.0 * map2.AR) : (1200.0 - 150.0 * (map2.AR - 5.0))) * map2.StackLeniency;
		int[] heights = new int[map2.Objects.Count];
		if (map2.FormatVersion < 6)
		{
			for (int i = 0; i < map2.Objects.Count; i++)
			{
				HitObject hitObject = map2.Objects[i];
				if (hitObject.Kind == ObjectKind.Spinner || (heights[i] != 0 && hitObject.Kind != ObjectKind.Slider))
				{
					continue;
				}
				double num2 = hitObject.End;
				int num3 = 0;
				for (int j = i + 1; j < map2.Objects.Count; j++)
				{
					HitObject hitObject2 = map2.Objects[j];
					if (hitObject2.Start - num2 > num)
					{
						break;
					}
					if (Vec.Distance(hitObject.Position, hitObject2.Position) < 3.0)
					{
						heights[i]++;
						num2 = hitObject2.Start;
					}
					else if (hitObject.Kind == ObjectKind.Slider && Vec.Distance(hitObject.PositionAt(hitObject.End), hitObject2.Position) < 3.0)
					{
						heights[j] -= ++num3;
						num2 = hitObject2.Start;
					}
				}
			}
			Offset();
			return;
		}
		for (int num4 = map2.Objects.Count - 1; num4 >= 0; num4--)
		{
			if (heights[num4] == 0 && map2.Objects[num4].Kind != ObjectKind.Spinner)
			{
				int num5 = num4;
				for (int num6 = num4 - 1; num6 >= 0; num6--)
				{
					HitObject hitObject3 = map2.Objects[num5];
					HitObject hitObject4 = map2.Objects[num6];
					if (hitObject4.Kind != ObjectKind.Spinner)
					{
						if (hitObject3.Start - ((hitObject3.Kind == ObjectKind.Circle) ? hitObject4.End : hitObject4.Start) > num)
						{
							break;
						}
						if (hitObject3.Kind == ObjectKind.Circle && hitObject4.Kind == ObjectKind.Slider && Vec.Distance(hitObject4.PositionAt(hitObject4.End), hitObject3.Position) < 3.0)
						{
							int num7 = heights[num5] - heights[num6] + 1;
							for (int k = num6 + 1; k <= num4; k++)
							{
								if (Vec.Distance(hitObject4.PositionAt(hitObject4.End), map2.Objects[k].Position) < 3.0)
								{
									heights[k] -= num7;
								}
							}
							break;
						}
						if (Vec.Distance((hitObject3.Kind == ObjectKind.Slider) ? hitObject4.PositionAt(hitObject4.End) : hitObject4.Position, hitObject3.Position) < 3.0)
						{
							heights[num6] = heights[num5] + 1;
							num5 = num6;
						}
					}
				}
			}
		}
		Offset();
		void Offset()
		{
			double num8 = (1.0 - 0.7 * (map2.CS - 5.0) / 5.0) / 2.0;
			for (int l = 0; l < map2.Objects.Count; l++)
			{
				map2.Objects[l].Position -= new Vec(1.0, 1.0) * ((double)heights[l] * num8 * 6.4);
			}
		}
	}
}
