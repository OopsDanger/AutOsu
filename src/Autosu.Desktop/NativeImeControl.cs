using System;
using System.Runtime.InteropServices;

namespace Autosu.Desktop;

internal sealed class NativeImeControl : IImeControl
{
	[DllImport("imm32.dll")]
	private static extern nint ImmGetDefaultIMEWnd(nint window);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SendMessageTimeoutW(nint window, uint msg, nint w, nint l, uint flags, uint timeout, out nint result);

	private static nint Control(nint host, int command, int value = 0)
	{
		if (SendMessageTimeoutW(host, 643u, command, value, 2u, 300u, out var result) == 0)
		{
			throw new InvalidOperationException("无法回读游戏输入法状态；当前输入法未响应，未发送后续输入。");
		}
		return result;
	}

	public nint Host(nint window)
	{
		return ImmGetDefaultIMEWnd(window);
	}

	public bool IsOpen(nint host)
	{
		return Control(host, 5) != 0;
	}

	public void SetOpen(nint host, bool open)
	{
		Control(host, 6, open ? 1 : 0);
	}

	public bool Focused(nint window)
	{
		return Native.GetForegroundWindow() == window;
	}

	public bool HasLayout(nint window)
	{
		return new NativeKeyboardLayouts().Read(window).Handle != 0;
	}
}
