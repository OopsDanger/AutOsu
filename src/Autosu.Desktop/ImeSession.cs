using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal sealed class ImeSession : IDisposable
{
	private readonly nint window;

	private readonly IImeControl control;

	private readonly Action<int> delay;

	private readonly Dictionary<nint, bool> original = new Dictionary<nint, bool>();

	private readonly HashSet<nint> changed = new HashSet<nint>();

	private readonly object gate = new object();

	private bool disposed;

	private int closeCount;

	public int CloseCount
	{
		get
		{
			lock (gate)
			{
				return closeCount;
			}
		}
	}

	public ImeSession(nint window, IImeControl? control = null, Action<int>? delay = null)
	{
		this.window = window;
		this.control = control ?? new NativeImeControl();
		this.delay = delay ?? new Action<int>(Thread.Sleep);
		Capture(this.control.Host(window));
	}

	private bool Capture(nint host)
	{
		if (host == 0)
		{
			if (!control.HasLayout(window))
			{
				throw new InvalidOperationException("无法读取游戏键盘布局。");
			}
			return false;
		}
		bool flag = control.IsOpen(host);
		original.TryAdd(host, flag);
		return flag;
	}

	public Task EnsureNavigationClosedAsync(CancellationToken ct)
	{
		return Task.Run(delegate
		{
			EnsureNavigationClosed(ct);
		}, ct);
	}

	private void EnsureNavigationClosed(CancellationToken ct)
	{
		lock (gate)
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			Guard();
			nint num = control.Host(window);
			if (!Capture(num))
			{
				return;
			}
			int num2 = 0;
			for (int i = 0; i < 12; i++)
			{
				Guard();
				nint num3 = control.Host(window);
				if (num3 != num)
				{
					num = num3;
					num2 = 0;
					Capture(num);
				}
				if (num == 0)
				{
					return;
				}
				if (control.IsOpen(num))
				{
					num2 = 0;
					if (i % 4 == 0)
					{
						changed.Add(num);
						control.SetOpen(num, open: false);
						closeCount++;
					}
				}
				else if (++num2 == 2)
				{
					return;
				}
				delay(25);
			}
			throw new InvalidOperationException("菜单切换后无法关闭游戏组合输入，已停止队列；请在当前输入法内切换至英文输入后重新运行，无需安装英文键盘。");
		}
		void Guard()
		{
			ct.ThrowIfCancellationRequested();
			if (!control.Focused(window))
			{
				throw new InputFocusLostException("osu! 已失去焦点，未发送后续菜单输入。");
			}
		}
	}

	public static void RequireClosed(nint window, IImeControl? reader = null)
	{
		IImeControl imeControl = reader ?? new NativeImeControl();
		nint num = imeControl.Host(window);
		if (num != 0 && imeControl.IsOpen(num))
		{
			throw new InvalidOperationException("游玩期间游戏组合输入已开启，已释放击打键；请重新运行。");
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			foreach (nint item in changed)
			{
				try
				{
					if (control.Host(window) == item)
					{
						control.SetOpen(item, original[item]);
					}
				}
				catch
				{
				}
			}
		}
	}
}
