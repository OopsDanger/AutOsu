using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class HitKeys
{
	public static HitKeyResolution Resolve(GameSnapshot snapshot, bool custom, string first, string second, HitKeyUsage usage)
	{
		usage.Validate();
		string text = (custom ? (first ?? "").Trim() : (snapshot.K1 ?? "").Trim());
		string text2 = (custom ? (second ?? "").Trim() : (snapshot.K2 ?? "").Trim());
		string message = (custom ? "请填写要使用的击打键。" : "尚未读取到游戏的击打键；请先进入单人选歌再运行。");
		if (text.Length == 0 && text2.Length == 0)
		{
			throw new ArgumentException(message);
		}
		ushort? num = ((text.Length == 0) ? null : new ushort?(Native.VirtualKey(text)));
		ushort? num2 = ((text2.Length == 0) ? null : new ushort?(Native.VirtualKey(text2)));
		int num3;
		if (num.HasValue)
		{
			ushort valueOrDefault = num.GetValueOrDefault();
			if (num2.HasValue)
			{
				ushort valueOrDefault2 = num2.GetValueOrDefault();
				num3 = ((valueOrDefault == valueOrDefault2) ? 1 : 0);
				goto IL_00ef;
			}
		}
		num3 = 0;
		goto IL_00ef;
		IL_00ef:
		bool flag = (byte)num3 != 0;
		if (flag && usage == HitKeyUsage.Alternate)
		{
			if (custom)
			{
				throw new ArgumentException("自定义的两个键相同，无法交替使用；请填两个不同的键，或把用法改成「只用一只键」。");
			}
			usage = HitKeyUsage.FirstOnly;
		}
		if (usage == HitKeyUsage.FirstOnly && !num.HasValue)
		{
			throw new ArgumentException(custom ? "请填写要使用的第一个击打键。" : "游戏未提供第一个击打键。");
		}
		if (usage == HitKeyUsage.SecondOnly && !num2.HasValue)
		{
			throw new ArgumentException(custom ? "请填写要使用的第二个击打键。" : "游戏未提供第二个击打键。");
		}
		if (usage == HitKeyUsage.Alternate && (!num.HasValue || !num2.HasValue))
		{
			throw new ArgumentException(custom ? "交替模式下需要两个击打键。" : "游戏的击打键尚未读取完整。");
		}
		string first2 = ((text.Length > 0) ? text : text2);
		string second2 = ((text2.Length > 0) ? text2 : text);
		return new HitKeyResolution(first2, second2, usage, custom, flag)
		{
			FirstKey = (num ?? num2.Value),
			SecondKey = (num2 ?? num.Value)
		};
	}
}
