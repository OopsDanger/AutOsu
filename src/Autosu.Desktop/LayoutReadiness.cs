using System;
using System.Diagnostics;
using System.IO;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class LayoutReadiness
{
	internal static void RequireFresh(GameSnapshot state, long nowTicks, long nowUnixMs, long receivedAfter = 0L, long settingsAfter = 0L)
	{
		if (state.Received == 0L || state.Received <= receivedAfter || Stopwatch.GetElapsedTime(state.Received, nowTicks).TotalMilliseconds > 1000.0)
		{
			throw new IOException("显示数据过期：等待返回游戏后的新状态。");
		}
		DisplaySettings display = state.Display;
		if ((object)display == null || display.Schema != 1 || display.ReadAt == 0L || display.ReadAt < settingsAfter || Math.Abs(nowUnixMs - display.ReadAt) > 1500)
		{
			throw new IOException("全屏布局尚未刷新：等待返回游戏后的新布局，请确认自带兼容服务已连接。");
		}
	}
}
