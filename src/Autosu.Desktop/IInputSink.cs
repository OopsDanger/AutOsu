using Autosu.Core;

namespace Autosu.Desktop;

internal interface IInputSink : IKeyboardSink
{
	void Move(Vec screen);
}
