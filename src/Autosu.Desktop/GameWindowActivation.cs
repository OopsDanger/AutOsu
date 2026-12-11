using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal static class GameWindowActivation
{
	public static async Task<nint> Acquire(Func<nint> locate, Func<nint, WindowDisplayObservation> observe, Action<nint, bool> activate, Action<string> report, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, int timeoutMs = 90000)
	{
		nint requested = 0;
		int changes = 0;
		int missingMs = 0;
		bool announced = false;
		for (int elapsed = 0; elapsed <= timeoutMs; elapsed += 50)
		{
			ct.ThrowIfCancellationRequested();
			nint num = locate();
			WindowDisplayObservation windowDisplayObservation = observe(num);
			if (num == 0 || !windowDisplayObservation.Exists)
			{
				missingMs += 50;
				if (missingMs > 5000)
				{
					throw new IOException("游戏进程已连接，但窗口重建超过 5 秒；未开始输入，请返回游戏后重试。");
				}
			}
			else
			{
				missingMs = 0;
				if (windowDisplayObservation.Foreground && windowDisplayObservation.Visible && !windowDisplayObservation.Minimized)
				{
					return num;
				}
				if (requested != num)
				{
					int num2 = changes + 1;
					changes = num2;
					if (num2 > 3)
					{
						throw new IOException("全屏窗口反复重建，已停止准备；未发送导航或击打。");
					}
					activate(num, windowDisplayObservation.Minimized || !windowDisplayObservation.Visible);
					requested = num;
				}
			}
			if (!announced)
			{
				report("游戏已连接，等待返回全屏游戏并取得前台焦点；F12 可停止，尚未发送导航或击打。");
				announced = true;
			}
			await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(50, ct);
		}
		throw new IOException("等待全屏 osu! 焦点超时；游戏已连接，未开始输入。请返回游戏后重新运行。");
	}
}
