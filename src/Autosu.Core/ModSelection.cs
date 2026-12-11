using System;
using System.Linq;

namespace Autosu.Core;

public sealed record ModSelection(string Difficulty = "None", string Rate = "None", string Failure = "None", bool HD = false, bool FL = false, bool SO = false, bool ScoreV2 = false, string Special = "None")
{
	public Mods ToMods()
	{
		return ModRules.Normalize(Group(Difficulty, new string[3] { "None", "EZ", "HR" }) | Group(Rate, new string[4] { "None", "HT", "DT", "NC" }) | Group(Failure, new string[4] { "None", "NF", "SD", "PF" }) | Group(Special, new string[5] { "None", "AP", "RX", "AT", "CM" }) | (HD ? Mods.HD : Mods.None) | (FL ? Mods.FL : Mods.None) | (SO ? Mods.SO : Mods.None) | (ScoreV2 ? Mods.ScoreV2 : Mods.None));
		static Mods Group(string value, string[] allowed)
		{
			if (!allowed.Contains(value))
			{
				throw new ArgumentException("非法 Mod 选项：" + value);
			}
			return Enum.Parse<Mods>(value);
		}
	}

	public static ModSelection FromMods(Mods value)
	{
		value = ModRules.Normalize(value);
		return new ModSelection(Pick(new Mods[2]
		{
			Mods.EZ,
			Mods.HR
		}), Pick(new Mods[3]
		{
			Mods.NC,
			Mods.DT,
			Mods.HT
		}), Pick(new Mods[3]
		{
			Mods.PF,
			Mods.SD,
			Mods.NF
		}), value.HasFlag(Mods.HD), value.HasFlag(Mods.FL), value.HasFlag(Mods.SO), value.HasFlag(Mods.ScoreV2), Pick(new Mods[4]
		{
			Mods.CM,
			Mods.AT,
			Mods.AP,
			Mods.RX
		}));
		string Pick(Mods[] choices)
		{
			return choices.FirstOrDefault((Mods m) => value.HasFlag(m)).ToString();
		}
	}

	public static Mods Parse(string text)
	{
		Mods mods = Mods.None;
		string[] array = text.Split(new char[4] { ' ', ',', '+', '|' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text2 in array)
		{
			if (!Enum.TryParse<Mods>(text2.Equals("RL", StringComparison.OrdinalIgnoreCase) ? "RX" : text2, ignoreCase: true, out var result) || !Enum.IsDefined(result))
			{
				throw new ArgumentException("未知 Mod：" + text2);
			}
			mods |= result;
		}
		return ModRules.Normalize(mods);
	}

	public static string Format(Mods value)
	{
		value = ModRules.Normalize(value);
		if (value.HasFlag(Mods.NC))
		{
			value &= ~Mods.DT;
		}
		if (value.HasFlag(Mods.PF))
		{
			value &= ~Mods.SD;
		}
		if (value.HasFlag(Mods.CM))
		{
			value &= ~Mods.AT;
		}
		if (value != 0)
		{
			return value.ToString().Replace(",", "");
		}
		return "";
	}
}
