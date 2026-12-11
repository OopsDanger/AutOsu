namespace Autosu.Desktop;

internal interface IImeControl
{
	nint Host(nint window);

	bool IsOpen(nint host);

	void SetOpen(nint host, bool open);

	bool Focused(nint window);

	bool HasLayout(nint window);
}
