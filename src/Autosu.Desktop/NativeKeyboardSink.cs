using System.Runtime.CompilerServices;

namespace Autosu.Desktop;

internal sealed class NativeKeyboardSink : IKeyboardSink
{
	[CompilerGenerated]
	private nint _003Clayout_003EP;

	public NativeKeyboardSink(nint layout)
	{
		_003Clayout_003EP = layout;
	}

	public void Key(ushort key, bool down)
	{
		Native.Key(key, down, _003Clayout_003EP);
	}
}
