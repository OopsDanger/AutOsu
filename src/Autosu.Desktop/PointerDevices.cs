using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Autosu.Desktop;

internal static class PointerDevices
{
	private struct Device
	{
		public nint Handle;

		public uint Type;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint GetRawInputDeviceList([Out] Device[]? devices, ref uint count, uint size);

	public static string Observe()
	{
		try
		{
			uint count = 0u;
			uint size = (uint)Marshal.SizeOf<Device>();
			if (GetRawInputDeviceList(null, ref count, size) == uint.MaxValue || count > 1024)
			{
				return "设备列表不可用；指针归属由落点读回验证";
			}
			Device[] array = new Device[count];
			if (GetRawInputDeviceList(array, ref count, size) == uint.MaxValue)
			{
				return "设备列表不可用";
			}
			bool flag = false;
			string[] array2 = new string[5] { "OpenTabletDriver.Daemon", "OpenTabletDriver.UX.Wpf", "WTabletServicePro", "TabletDriver", "HuionTablet" };
			for (int i = 0; i < array2.Length; i++)
			{
				Process[] processesByName = Process.GetProcessesByName(array2[i]);
				foreach (Process obj in processesByName)
				{
					flag = true;
					obj.Dispose();
				}
			}
			return $"系统指针设备 {array.Count((Device d) => d.Type == 0)} 个；数位板驱动提示：{(flag ? "发现" : "未发现（不代表没有数位板）")}；未改变设置";
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
		{
			return "设备只读探测不可用；指针来源未确认";
		}
	}
}
