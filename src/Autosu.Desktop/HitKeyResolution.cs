using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record HitKeyResolution(string First, string Second, HitKeyUsage Usage, bool Custom, bool SameKey)
{
	public ushort FirstKey { get; set; }

	public ushort SecondKey { get; set; }

	public string Display => Usage switch
	{
		HitKeyUsage.FirstOnly => First, 
		HitKeyUsage.SecondOnly => Second, 
		_ => First + " / " + Second, 
	};

	public string Summary => (Custom ? "自定义 " : "游戏 ") + Display + ((Usage == HitKeyUsage.Alternate) ? "（交替）" : "（只用一只键）") + (SameKey ? " · 两侧键位相同" : "");
}
