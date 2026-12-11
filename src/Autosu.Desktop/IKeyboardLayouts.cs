namespace Autosu.Desktop;

internal interface IKeyboardLayouts
{
	KeyboardLayoutInfo Read(nint window);

	nint[] Installed();

	bool Request(nint window, nint layout);
}
