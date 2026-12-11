namespace Autosu.Core;

public static class ClockStopText
{
	public static string Describe(string reason, string prefix = "")
	{
		switch (reason)
		{
		case "startup synchronization timeout":
		case "startup progression timeout":
			return "游戏开局后歌曲时钟一直没有开始前进，软件没有发送任何输入。请回到选歌重新进入本局；反复出现就按一下 Esc 解除暂停，或者重启 osu!。";
		case "startup context timeout":
			return "没有读到当前这一局的时钟状态，软件没有发送任何输入。请回到选歌重新进入本局。";
		default:
			return prefix + reason;
		}
	}
}
