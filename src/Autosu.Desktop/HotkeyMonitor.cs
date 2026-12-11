using System;

namespace Autosu.Desktop;

internal static class HotkeyMonitor
{
	internal static void Run(Func<int, short> read, Action stop, Action toggle, Action poll, Func<bool> cancelled, Action<bool> health, Action<Exception> fault, Action<int> sleep)
	{
		bool flag = false;
		health(obj: true);
		try
		{
			while (!cancelled())
			{
				if (((uint)read(123) & 0x8000u) != 0)
				{
					stop();
				}
				bool num = (read(120) & 0x8000) != 0;
				if (num && !flag)
				{
					toggle();
				}
				flag = num;
				poll();
				sleep(8);
			}
		}
		catch (OperationCanceledException) when (cancelled())
		{
		}
		catch (Exception obj)
		{
			health(obj: false);
			stop();
			fault(obj);
		}
		finally
		{
			health(obj: false);
		}
	}
}
