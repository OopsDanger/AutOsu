using System.IO;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record WindowDisplayObservation(bool Exists, bool Visible, bool Minimized, bool Foreground, ClientArea? Client, DisplayOutput? Output, double? OutputAgeMs, string? OutputIssue)
{
	public bool WaitingForForeground(DisplaySettings? settings)
	{
		if (Exists && !Foreground)
		{
			if (!Minimized && Visible)
			{
				return settings?.Fullscreen.GetValueOrDefault() ?? false;
			}
			return true;
		}
		return false;
	}

	public void RequireVisible()
	{
		if (!Exists)
		{
			throw new IOException("游戏窗口已关闭或重建，等待重新连接。");
		}
		if (!Visible || Minimized)
		{
			throw new IOException("游戏已连接，等待返回全屏游戏并恢复窗口；尚未开始输入。");
		}
		if ((object)Client == null)
		{
			throw new IOException("游戏客户区读取失败，等待 Windows 完成全屏切换。");
		}
	}
}
