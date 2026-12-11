namespace Autosu.Desktop;

internal interface IKeyboardSink
{
	void Key(ushort key, bool down);
}
