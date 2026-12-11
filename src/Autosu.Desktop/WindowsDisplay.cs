using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class WindowsDisplay
{
	private struct MonitorInfo
	{
		public uint Size;

		public Native.Rect Monitor;

		public Native.Rect Work;

		public uint Flags;
	}

	private struct Luid
	{
		public uint Low;

		public int High;
	}

	private struct SourceInfo
	{
		public Luid Adapter;

		public uint Id;

		public uint ModeIndex;

		public uint Status;
	}

	private struct TargetInfo
	{
		public Luid Adapter;

		public uint Id;

		public uint ModeIndex;

		public uint Technology;

		public uint Rotation;

		public uint Scaling;

		public uint Numerator;

		public uint Denominator;

		public uint Scanline;

		public int Available;

		public uint Status;
	}

	private struct PathInfo
	{
		public SourceInfo Source;

		public TargetInfo Target;

		public uint Flags;
	}

	[StructLayout(LayoutKind.Explicit, Size = 64)]
	private struct ModeInfo
	{
		[FieldOffset(0)]
		public uint Type;

		[FieldOffset(4)]
		public uint Id;

		[FieldOffset(8)]
		public Luid Adapter;

		[FieldOffset(16)]
		public uint Width;

		[FieldOffset(20)]
		public uint Height;

		[FieldOffset(28)]
		public int X;

		[FieldOffset(32)]
		public int Y;

		[FieldOffset(40)]
		public uint ActiveWidth;

		[FieldOffset(44)]
		public uint ActiveHeight;
	}

	private sealed record Outputs(DisplayOutput[] Items, long At, string? Issue);

	private static class Cache
	{
		internal static Outputs Snapshot;

		static Cache()
		{
			Snapshot = new Outputs(Array.Empty<DisplayOutput>(), 0L, "Windows 当前显示模式尚未就绪");
			Task.Run(async delegate
			{
				while (true)
				{
					try
					{
						Volatile.Write(ref Snapshot, new Outputs(ReadOutputs(), Stopwatch.GetTimestamp(), null));
					}
					catch (Exception ex) when (((ex is IOException || ex is Win32Exception) ? 1 : 0) != 0)
					{
						Volatile.Write(ref Snapshot, new Outputs(Array.Empty<DisplayOutput>(), Stopwatch.GetTimestamp(), ex.Message));
					}
					await Task.Delay(200).ConfigureAwait(continueOnCapturedContext: false);
				}
			});
		}
	}

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint window, uint flags);

	[DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
	private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

	[DllImport("user32.dll")]
	private static extern uint GetDpiForWindow(nint window);

	[DllImport("user32.dll")]
	private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

	[DllImport("user32.dll")]
	private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, nint topology);

	internal static (int Source, int Target, int Path, int Mode) StructureSizes()
	{
		return (Source: Marshal.SizeOf<SourceInfo>(), Target: Marshal.SizeOf<TargetInfo>(), Path: Marshal.SizeOf<PathInfo>(), Mode: Marshal.SizeOf<ModeInfo>());
	}

	private static DisplayOutput[] ReadOutputs()
	{
		for (int i = 0; i < 3; i++)
		{
			int displayConfigBufferSizes = GetDisplayConfigBufferSizes(2u, out var paths, out var modes);
			if (displayConfigBufferSizes != 0)
			{
				throw new IOException($"Windows 显示模式读取失败（代码 {displayConfigBufferSizes}）");
			}
			if (paths > 64 || modes > 256)
			{
				throw new IOException("Windows 显示模式数量异常，未采用布局。");
			}
			PathInfo[] array = new PathInfo[paths];
			ModeInfo[] array2 = new ModeInfo[modes];
			displayConfigBufferSizes = QueryDisplayConfig(2u, ref paths, array, ref modes, array2, 0);
			switch (displayConfigBufferSizes)
			{
			default:
				throw new IOException($"Windows 显示路径读取失败（代码 {displayConfigBufferSizes}）");
			case 0:
			{
				List<DisplayOutput> list = new List<DisplayOutput>();
				foreach (PathInfo item in array.Take((int)paths))
				{
					if (item.Source.ModeIndex >= modes)
					{
						continue;
					}
					ModeInfo modeInfo = array2[item.Source.ModeIndex];
					if (modeInfo.Type != 1 || modeInfo.Id != item.Source.Id || !modeInfo.Adapter.Equals(item.Source.Adapter) || modeInfo.Width == 0 || modeInfo.Height == 0)
					{
						continue;
					}
					uint num = 0u;
					uint num2 = 0u;
					if (item.Target.ModeIndex < modes)
					{
						ModeInfo modeInfo2 = array2[item.Target.ModeIndex];
						if (modeInfo2.Type == 2 && modeInfo2.Id == item.Target.Id && modeInfo2.Adapter.Equals(item.Target.Adapter))
						{
							num = modeInfo2.ActiveWidth;
							num2 = modeInfo2.ActiveHeight;
						}
					}
					list.Add(new DisplayOutput(modeInfo.X, modeInfo.Y, modeInfo.Width, modeInfo.Height, num, num2, (int)item.Target.Scaling, (int)item.Target.Rotation));
				}
				return list.Distinct().ToArray();
			}
			case 122:
				break;
			}
		}
		throw new IOException("Windows 正在切换显示模式，等待重新读取。");
	}

	internal static WindowDisplayObservation Observe(nint window)
	{
		int num;
		int num2;
		if (window != 0)
		{
			num = (Native.IsWindow(window) ? 1 : 0);
			if (num != 0)
			{
				num2 = (Native.IsWindowVisible(window) ? 1 : 0);
				goto IL_0018;
			}
		}
		else
		{
			num = 0;
		}
		num2 = 0;
		goto IL_0018;
		IL_0018:
		bool visible = (byte)num2 != 0;
		bool minimized = num != 0 && Native.IsIconic(window);
		bool foreground = num != 0 && Native.GetForegroundWindow() == window;
		ClientArea client = null;
		DisplayOutput output = null;
		Native.Point point = default(Native.Point);
		int num3 = (int)((num != 0) ? GetDpiForWindow(window) : 96);
		if (num3 <= 0)
		{
			num3 = 96;
		}
		if (num != 0 && Native.GetClientRect(window, out var rect) && Native.ClientToScreen(window, ref point) && rect.Right > rect.Left && rect.Bottom > rect.Top)
		{
			client = new ClientArea(point.X, point.Y, rect.Right - rect.Left, rect.Bottom - rect.Top, num3);
		}
		Outputs outputs = Volatile.Read(ref Cache.Snapshot);
		double? outputAgeMs = ((outputs.At == 0L) ? null : new double?(Stopwatch.GetElapsedTime(outputs.At).TotalMilliseconds));
		string outputIssue = outputs.Issue;
		if (num != 0 && outputAgeMs.HasValue && outputAgeMs.GetValueOrDefault() <= 1000.0)
		{
			MonitorInfo info = new MonitorInfo
			{
				Size = (uint)Marshal.SizeOf<MonitorInfo>()
			};
			if (GetMonitorInfo(MonitorFromWindow(window, 2u), ref info))
			{
				DisplayOutput[] candidates = outputs.Items.Where((DisplayOutput o) => Math.Abs(o.X - (double)info.Monitor.Left) <= 1.0 && Math.Abs(o.Y - (double)info.Monitor.Top) <= 1.0).ToArray();
				if (candidates.Length == 1)
				{
					output = candidates[0];
				}
				else if (candidates.Length > 1 && candidates.All((DisplayOutput o) => o.Width == candidates[0].Width && o.Height == candidates[0].Height))
				{
					output = candidates[0]with
					{
						PanelWidth = 0.0,
						PanelHeight = 0.0,
						Scaling = 0
					};
				}
				else
				{
					outputIssue = "Windows 显示路径仍有歧义，等待布局更新。";
				}
			}
		}
		else if (outputs.At != 0L)
		{
			outputIssue = "Windows 显示模式数据过期，等待显示驱动响应。";
		}
		return new WindowDisplayObservation((byte)num != 0, visible, minimized, foreground, client, output, outputAgeMs, outputIssue);
	}
}
