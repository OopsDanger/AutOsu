using System;
using System.Globalization;

namespace Autosu.Desktop;

internal static class WelcomeCopy
{
	internal static readonly string[] Greetings = new string[5] { "欢迎回来，{0}", "又见面了，{0}", "你好呀，{0}", "很高兴见到你，{0}", "好久不见，{0}" };

	internal static readonly string[] Lines = new string[12]
	{
		"让指尖，遇见今天的风。", "把片刻留给旋律。", "风有归处，曲有回响。", "轻轻落下，恰好相逢。", "今日也有值得心动的节拍。", "趁光正好，听一段喜欢。", "让每次出发，都有回声。", "云慢慢走，歌轻轻响。", "把忙碌暂放，让旋律经过。", "沿着节拍，拾起一束光。",
		"心有所向，指尖有声。", "听见微风，也听见自己。"
	};

	public static string? DisplayNameOverride { get; set; }

	public static int Next(Random random, int count, int previous)
	{
		if (count < 2)
		{
			return 0;
		}
		if (previous < 0)
		{
			return random.Next(count);
		}
		int num = random.Next(count - 1);
		if (num < previous || previous < 0)
		{
			return num;
		}
		return num + 1;
	}

	public static string Name(string user)
	{
		if (!string.IsNullOrWhiteSpace(user))
		{
			return user.Trim();
		}
		return "朋友";
	}

	public static bool ShortEnough(string text)
	{
		return StringInfo.ParseCombiningCharacters(text).Length <= 20;
	}
}
