using System.IO;

namespace Autosu.Desktop;

internal sealed class InputFocusLostException : IOException
{
	public InputFocusLostException(string message = "osu! 已失去焦点，输入已停止；请回到选歌界面再运行未完成项。")
		: base(message)
	{
	}
}
