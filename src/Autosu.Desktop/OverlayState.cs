using System;
using System.Diagnostics;
using System.Linq;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class OverlayState
{
	private GameSnapshot? previous;

	private Guid? rejectedContext;

	public OverlayView Update(GameSnapshot s, bool connected, long now, OverlayRunContext? run)
	{
		bool flag = connected && s.Received > 0 && now >= s.Received && (double)(now - s.Received) / (double)Stopwatch.Frequency <= 1.0;
		GameSnapshot gameSnapshot = previous;
		bool flag2 = (object)gameSnapshot != null && (!string.Equals(gameSnapshot.Hash, s.Hash, StringComparison.OrdinalIgnoreCase) || gameSnapshot.Mods != s.Mods);
		int num;
		if (s.State == 2)
		{
			GameSnapshot? gameSnapshot2 = previous;
			num = (((object)gameSnapshot2 == null || gameSnapshot2.State != 2) ? 1 : 0);
		}
		else
		{
			num = 0;
		}
		bool flag3 = (byte)num != 0;
		GameSnapshot gameSnapshot3 = previous;
		int num2;
		if ((object)gameSnapshot3 != null && gameSnapshot3.State == 2)
		{
			double? liveTime = gameSnapshot3.LiveTime;
			if (liveTime.HasValue)
			{
				double valueOrDefault = liveTime.GetValueOrDefault();
				if (s.State == 2)
				{
					liveTime = s.LiveTime;
					if (liveTime.HasValue)
					{
						double valueOrDefault2 = liveTime.GetValueOrDefault();
						num2 = ((valueOrDefault2 < valueOrDefault - 250.0) ? 1 : 0);
						goto IL_00fa;
					}
				}
			}
		}
		num2 = 0;
		goto IL_00fa;
		IL_00fa:
		bool flag4 = (byte)num2 != 0;
		GameSnapshot gameSnapshot4 = previous;
		bool flag5 = (object)gameSnapshot4 != null && gameSnapshot4.State == 2 && s.State == 2 && Total(s) < Total(gameSnapshot4);
		if (flag && (flag3 || flag2 || flag4 || flag5) && !flag3 && !flag2 && (flag4 || flag5) && (object)run != null && run.StartedAt < s.Received)
		{
			rejectedContext = run.Id;
		}
		if (flag)
		{
			previous = s;
		}
		string text = ((!flag || (object)run == null || !(rejectedContext != run.Id) || s.Received < run.StartedAt || !string.Equals(s.Hash, run.Hash, StringComparison.OrdinalIgnoreCase) || !SameMods(s.Mods, run.Mods)) ? "手动游玩" : (run.Control switch
		{
			ControlMode.AimOnly => "软件移动 · 你来按键", 
			ControlMode.KeysOnly => "你来移动 · 软件按键", 
			_ => (!ExecutionPolicy.SoftwareInput(run.Mods)) ? ExecutionPolicy.Description(run.Mods) : ((run.Mode == AimMode.Mechanical) ? "机械模式" : "人手模式"), 
		}));
		string text2 = text;
		string text3 = Clean(s.Title);
		string text4 = Clean(s.Difficulty);
		if (text3.Length == 0)
		{
			text3 = "曲目暂不可用";
		}
		if (text4.Length > 0)
		{
			text3 = text3 + " [" + text4 + "]";
		}
		return new OverlayView(flag ? text3 : "数据暂不可用", flag ? text2 : "等待状态更新", !flag);
	}

	public OverlayView StatusView(GameSnapshot s, bool connected, long now, OverlayStatus status)
	{
		if (!connected || s.Received <= 0 || now < s.Received || !((double)(now - s.Received) / (double)Stopwatch.Frequency <= 1.0))
		{
			return new OverlayView("状态服务未连接", "等待状态连接", Stale: true, null, OverlayTone.Warning);
		}
		string text = Safe(status.Headline, 80);
		return new OverlayView((text.Length == 0) ? "AutOsu" : text, Safe(status.Message, 220), Stale: false, (status.Footer == null) ? null : Safe(status.Footer, 90), status.Tone);
	}

	private static long Total(GameSnapshot s)
	{
		return (long)s.N300 + (long)s.N100 + s.N50 + s.Misses;
	}

	private static string Clean(string s, int max = 240)
	{
		return new string(s.Where((char c) => !char.IsControl(c)).Take(max).ToArray());
	}

	private static string Safe(string? value, int max)
	{
		if (value != null)
		{
			return Clean(ResultStore.Redact(value), max);
		}
		return "";
	}

	private static bool SameMods(Mods actual, Mods expected)
	{
		try
		{
			return ModRules.Normalize(actual) == ModRules.Normalize(expected);
		}
		catch (ArgumentException)
		{
			return false;
		}
	}

	public static OverlayBounds Place(ClientArea client, OverlayCorner corner)
	{
		return Place(client, corner, 324, 76);
	}

	public static OverlayBounds Place(ClientArea client, OverlayCorner corner, int widthBase, int heightBase)
	{
		double num = (double)Math.Max(1, client.Dpi) / 96.0;
		int num2 = (int)Math.Round(12.0 * num);
		int num3 = (int)Math.Round((double)widthBase * num);
		int num4 = (int)Math.Round((double)heightBase * num);
		double num5 = Math.Min(1.0, Math.Min(Math.Max(1.0, client.Width - (double)(2 * num2)) / (double)num3, Math.Max(1.0, client.Height - (double)(2 * num2)) / (double)num4));
		num3 = Math.Max(1, (int)((double)num3 * num5));
		num4 = Math.Max(1, (int)((double)num4 * num5));
		num2 = Math.Max(0, Math.Min(num2, (int)Math.Min((client.Width - (double)num3) / 2.0, (client.Height - (double)num4) / 2.0)));
		bool flag = ((corner == OverlayCorner.TopRight || corner == OverlayCorner.BottomRight) ? true : false);
		bool flag2 = flag;
		flag = (uint)(corner - 2) <= 1u;
		bool flag3 = flag;
		return new OverlayBounds((int)Math.Round(client.X + (flag2 ? (client.Width - (double)num3 - (double)num2) : ((double)num2))), (int)Math.Round(client.Y + (flag3 ? (client.Height - (double)num4 - (double)num2) : ((double)num2))), num3, num4);
	}
}
