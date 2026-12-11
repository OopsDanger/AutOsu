using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Autosu.Desktop;

internal static class GlassBackdrop
{
	private struct Margins
	{
		public int Left;

		public int Right;

		public int Top;

		public int Bottom;
	}

	private struct Accent
	{
		public int State;

		public int Flags;

		public uint Color;

		public int Animation;
	}

	private struct Composition
	{
		public int Attribute;

		public nint Data;

		public int Size;
	}

	internal const int CompatibilityAccentState = 3;

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

	[DllImport("dwmapi.dll")]
	private static extern int DwmExtendFrameIntoClientArea(nint window, ref Margins margins);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetWindowCompositionAttribute(nint window, ref Composition data);

	public static string Apply(Window window, bool rendering, uint tint = 1625485270u, bool overlay = false)
	{
		if (rendering)
		{
			return "Opaque fallback: offline fixture";
		}
		if (SystemParameters.HighContrast)
		{
			return "Opaque fallback: high contrast";
		}
		if (SystemParameters.IsRemoteSession)
		{
			return "Opaque fallback: remote session";
		}
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"))
		{
			object obj = registryKey?.GetValue("EnableTransparency");
			if (obj is int && (int)obj == 0)
			{
				return "Opaque fallback: system transparency disabled";
			}
		}
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle == 0)
		{
			return "Opaque fallback: window not ready";
		}
		if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
		{
			int value = ((!overlay) ? 1 : 2);
			DwmSetWindowAttribute(handle, 33, ref value, 4);
		}
		try
		{
			bool flag = false;
			string result = "Opaque fallback";
			if (!overlay && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
			{
				int value2 = 3;
				flag = DwmSetWindowAttribute(handle, 38, ref value2, 4) == 0;
				result = "Windows Desktop Acrylic";
			}
			else if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
			{
				Accent accent = default(Accent);
				accent.State = (overlay ? 4 : 3);
				accent.Flags = 2;
				accent.Color = tint;
				Accent structure = accent;
				nint num = Marshal.AllocHGlobal(Marshal.SizeOf<Accent>());
				try
				{
					Marshal.StructureToPtr(structure, num, fDeleteOld: false);
					Composition composition = default(Composition);
					composition.Attribute = 19;
					composition.Data = num;
					composition.Size = Marshal.SizeOf<Accent>();
					Composition data = composition;
					flag = SetWindowCompositionAttribute(handle, ref data);
				}
				finally
				{
					Marshal.FreeHGlobal(num);
				}
				result = (overlay ? "Windows compositor acrylic (overlay)" : "Windows compositor blur (lightweight)");
			}
			if (!flag)
			{
				return "Opaque fallback: compositor rejected backdrop";
			}
			Margins margins = default(Margins);
			margins.Left = -1;
			margins.Right = -1;
			margins.Top = -1;
			margins.Bottom = -1;
			Margins margins2 = margins;
			if (DwmExtendFrameIntoClientArea(handle, ref margins2) != 0)
			{
				return "Opaque fallback: glass frame unavailable";
			}
			if (PresentationSource.FromVisual(window) is HwndSource hwndSource)
			{
				hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
			}
			window.Background = Brushes.Transparent;
			return result;
		}
		catch (Exception ex) when (((ex is EntryPointNotFoundException || ex is DllNotFoundException || ex is ExternalException) ? 1 : 0) != 0)
		{
			return "Opaque fallback: " + ex.GetType().Name;
		}
	}
}
