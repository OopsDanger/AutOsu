using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace Autosu.Desktop;

internal sealed class NativeKeyboardLayouts : IKeyboardLayouts
{
	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint process);

	[DllImport("user32.dll")]
	private static extern nint GetKeyboardLayout(uint thread);

	[DllImport("user32.dll")]
	private static extern int GetKeyboardLayoutList(int count, [Out] nint[]? layouts);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

	internal static bool English(nint layout)
	{
		return (((IntPtr)layout).ToInt64() & 0x3FF) == 9;
	}

	public KeyboardLayoutInfo Read(nint window)
	{
		uint process;
		uint windowThreadProcessId = GetWindowThreadProcessId(window, out process);
		nint num = ((windowThreadProcessId == 0) ? 0 : GetKeyboardLayout(windowThreadProcessId));
		return new KeyboardLayoutInfo(num, num != 0 && English(num));
	}

	public nint[] Installed()
	{
		int keyboardLayoutList = GetKeyboardLayoutList(0, null);
		if (keyboardLayoutList <= 0)
		{
			return Array.Empty<nint>();
		}
		nint[] array = new nint[keyboardLayoutList];
		int keyboardLayoutList2 = GetKeyboardLayoutList(keyboardLayoutList, array);
		return array.Take(Math.Max(0, keyboardLayoutList2)).ToArray();
	}

	public bool Request(nint window, nint layout)
	{
		return PostMessageW(window, 80u, 0, layout);
	}

	public static void RequireUnchanged(IKeyboardLayouts layouts, nint window, KeyboardLayoutInfo expected)
	{
		if (expected.Handle == 0 || layouts.Read(window) != expected)
		{
			throw new InvalidOperationException("osu! 输入法布局改变，已停止输入。");
		}
	}
}
