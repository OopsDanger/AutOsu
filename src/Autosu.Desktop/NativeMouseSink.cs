using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class NativeMouseSink : IMouseSink, ICursorReadback
{
	public Vec ReadCursor()
	{
		return Native.ActualCursor();
	}

	public void Move(Vec screen)
	{
		Native.Move(screen);
	}
}
