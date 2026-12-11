using System.Runtime.CompilerServices;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class NativeInputSink : IInputSink, IKeyboardSink, ICursorReadback
{
	[CompilerGenerated]
	private nint _003Clayout_003EP;

	public NativeInputSink(nint layout)
	{
		_003Clayout_003EP = layout;
	}

	public Vec ReadCursor()
	{
		return Native.ActualCursor();
	}

	public void Move(Vec screen)
	{
		Native.Move(screen);
	}

	public void Key(ushort key, bool down)
	{
		Native.Key(key, down, _003Clayout_003EP);
	}
}
