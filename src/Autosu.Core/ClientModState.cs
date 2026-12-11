using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Autosu.Core;

public sealed record ClientModState(bool Known, bool Supported, Mods Value, double Rate, string? Error)
{
	public static ClientModState ParseLazer(JsonElement array, double? observedRate)
	{
		if (array.ValueKind != JsonValueKind.Array)
		{
			return new ClientModState(Known: false, Supported: false, Mods.None, 0.0, "Mods 数组尚未读取。");
		}
		Mods mods = Mods.None;
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (JsonElement item in array.EnumerateArray())
		{
			if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("acronym", out var value) || value.ValueKind != JsonValueKind.String)
			{
				return new ClientModState(Known: true, Supported: false, mods, 0.0, "Mods 数据格式无效。");
			}
			string @string = value.GetString();
			Mods? mods2;
			if (@string != null)
			{
				int length = @string.Length;
				if (length == 2)
				{
					switch (@string[1])
					{
					case 'F':
						break;
					case 'Z':
						goto IL_0164;
					case 'R':
						goto IL_017a;
					case 'D':
						goto IL_0190;
					case 'L':
						goto IL_01b7;
					case 'T':
						goto IL_01cd;
					case 'C':
						goto IL_0205;
					case 'O':
						goto IL_021b;
					case 'X':
						goto IL_0231;
					case 'P':
						goto IL_0247;
					case 'N':
						if (@string == "CN")
						{
							goto IL_0379;
						}
						goto IL_0395;
					case 'M':
						if (@string == "CM")
						{
							goto IL_0379;
						}
						goto IL_0395;
					case '2':
						goto IL_0289;
					default:
						goto IL_0395;
						IL_0379:
						mods2 = Mods.CM;
						goto IL_03a1;
					}
					if (!(@string == "NF"))
					{
						if (!(@string == "PF"))
						{
							goto IL_0395;
						}
						mods2 = Mods.PF;
					}
					else
					{
						mods2 = Mods.NF;
					}
					goto IL_03a1;
				}
				if (length == 3 && @string == "SV2")
				{
					goto IL_0387;
				}
			}
			goto IL_0395;
			IL_0164:
			if (!(@string == "EZ"))
			{
				goto IL_0395;
			}
			mods2 = Mods.EZ;
			goto IL_03a1;
			IL_0205:
			if (!(@string == "NC"))
			{
				goto IL_0395;
			}
			mods2 = Mods.NC;
			goto IL_03a1;
			IL_01cd:
			switch (@string)
			{
			case "DT":
				break;
			case "HT":
				goto IL_031a;
			case "AT":
				goto IL_036b;
			default:
				goto IL_0395;
			}
			mods2 = Mods.DT;
			goto IL_03a1;
			IL_036b:
			mods2 = Mods.AT;
			goto IL_03a1;
			IL_031a:
			mods2 = Mods.HT;
			goto IL_03a1;
			IL_0190:
			if (!(@string == "HD"))
			{
				if (!(@string == "SD"))
				{
					goto IL_0395;
				}
				mods2 = Mods.SD;
			}
			else
			{
				mods2 = Mods.HD;
			}
			goto IL_03a1;
			IL_0395:
			mods2 = null;
			goto IL_03a1;
			IL_01b7:
			if (!(@string == "FL"))
			{
				goto IL_0395;
			}
			mods2 = Mods.FL;
			goto IL_03a1;
			IL_0289:
			if (@string == "V2")
			{
				goto IL_0387;
			}
			goto IL_0395;
			IL_0387:
			mods2 = Mods.ScoreV2;
			goto IL_03a1;
			IL_0247:
			if (!(@string == "AP"))
			{
				goto IL_0395;
			}
			mods2 = Mods.AP;
			goto IL_03a1;
			IL_017a:
			if (!(@string == "HR"))
			{
				goto IL_0395;
			}
			mods2 = Mods.HR;
			goto IL_03a1;
			IL_0231:
			if (!(@string == "RX"))
			{
				goto IL_0395;
			}
			mods2 = Mods.RX;
			goto IL_03a1;
			IL_03a1:
			Mods? mods3 = mods2;
			if (!mods3.HasValue || !hashSet.Add(@string))
			{
				return new ClientModState(Known: true, Supported: false, mods, 0.0, "不支持或重复的 lazer Mod：" + @string);
			}
			JsonElement value2;
			bool flag = item.TryGetProperty("settings", out value2);
			if (flag)
			{
				JsonValueKind valueKind = value2.ValueKind;
				bool flag2 = ((valueKind == JsonValueKind.Undefined || valueKind == JsonValueKind.Null) ? true : false);
				flag = !flag2;
			}
			if (flag)
			{
				if (value2.ValueKind != JsonValueKind.Object)
				{
					return new ClientModState(Known: true, Supported: false, mods, 0.0, "Mod 设置格式无效：" + @string);
				}
				foreach (JsonProperty item2 in value2.EnumerateObject())
				{
					if (!DefaultSetting(@string, item2.Name, item2.Value))
					{
						return new ClientModState(Known: true, Supported: false, mods, 0.0, "尚未支持自定义 Mod 参数：" + @string + "/" + item2.Name);
					}
				}
			}
			mods |= mods3.Value;
			continue;
			IL_021b:
			if (!(@string == "SO"))
			{
				goto IL_0395;
			}
			mods2 = Mods.SO;
			goto IL_03a1;
		}
		try
		{
			mods = ModRules.Normalize(mods);
		}
		catch (ArgumentException ex)
		{
			return new ClientModState(Known: true, Supported: false, mods, 0.0, ex.Message);
		}
		double num = ModRules.Rate(mods);
		if (!observedRate.HasValue || !double.IsFinite(observedRate.Value) || Math.Abs(observedRate.Value - num) > 1E-06)
		{
			return new ClientModState(Known: true, Supported: false, mods, num, "Mods 与实际速率不一致或速率缺失。");
		}
		return new ClientModState(Known: true, Supported: true, mods, num, null);
	}

	private static bool DefaultSetting(string mod, string key, JsonElement value)
	{
		switch (mod)
		{
		case "DT":
			if (!(key == "speed_change"))
			{
				goto IL_013c;
			}
			goto IL_01ea;
		case "NC":
			if (!(key == "speed_change"))
			{
				break;
			}
			goto IL_01ea;
		case "HT":
			if (key == "speed_change")
			{
				return Number(0.75);
			}
			goto IL_013c;
		case "EZ":
			if (!(key == "retries"))
			{
				break;
			}
			return Number(2.0);
		case "SD":
			if (!(key == "restart"))
			{
				if (!(key == "fail_on_slider_tail"))
				{
					break;
				}
				return Boolean(expected: false);
			}
			return Boolean(expected: false);
		case "PF":
			if (!(key == "restart"))
			{
				break;
			}
			return Boolean(expected: true);
		case "HD":
			if (!(key == "only_fade_approach_circles"))
			{
				break;
			}
			return Boolean(expected: false);
		case "FL":
			{
				switch (key)
				{
				case "follow_delay":
					return Number(120.0);
				case "size_multiplier":
					return Number(1.0);
				case "combo_based_size":
					return Boolean(expected: true);
				}
				break;
			}
			IL_013c:
			if (!(key == "adjust_pitch"))
			{
				break;
			}
			return Boolean(expected: false);
			IL_01ea:
			return Number(1.5);
		}
		return false;
		bool Boolean(bool expected)
		{
			return (int)value.ValueKind == (expected ? 5 : 6);
		}
		bool Number(double expected)
		{
			if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var value2) && double.IsFinite(value2))
			{
				return Math.Abs(value2 - expected) < 1E-06;
			}
			return false;
		}
	}

	public static string[] LazerAcronyms(Mods mods)
	{
		ModSelection modSelection = ModSelection.FromMods(mods);
		List<string> list = new List<string>();
		string[] array = new string[4] { modSelection.Difficulty, modSelection.Rate, modSelection.Failure, modSelection.Special };
		foreach (string text in array)
		{
			if (text != "None")
			{
				list.Add((text == "CM") ? "CN" : text);
			}
		}
		if (modSelection.HD)
		{
			list.Add("HD");
		}
		if (modSelection.FL)
		{
			list.Add("FL");
		}
		if (modSelection.SO)
		{
			list.Add("SO");
		}
		if (modSelection.ScoreV2)
		{
			list.Add("SV2");
		}
		return list.ToArray();
	}
}
