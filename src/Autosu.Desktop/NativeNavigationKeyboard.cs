namespace Autosu.Desktop;

internal sealed class NativeNavigationKeyboard : INavigationKeyboard
{
	public bool Focused(nint window)
	{
		return Native.GetForegroundWindow() == window;
	}

	public nint Layout(nint window)
	{
		return new NativeKeyboardLayouts().Read(window).Handle;
	}

	public void Key(ushort key, bool down, nint layout)
	{
		Native.Key(key, down, layout);
	}

	public void Unicode(char value, bool down)
	{
		Native.Unicode(value, down);
	}

	public bool IsHeld(ushort key)
	{
		return (Native.GetAsyncKeyState(key) & 0x8000) != 0;
	}
}
