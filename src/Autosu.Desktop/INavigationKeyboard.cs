namespace Autosu.Desktop;

internal interface INavigationKeyboard
{
	bool Focused(nint window);

	nint Layout(nint window);

	void Key(ushort key, bool down, nint layout);

	void Unicode(char value, bool down);

	bool IsHeld(ushort key)
	{
		return false;
	}
}
