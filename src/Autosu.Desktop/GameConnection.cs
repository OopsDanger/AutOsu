using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Autosu.Desktop;

internal static class GameConnection
{
	public static string? LastProbeIssue { get; private set; }

	public static nint Window(Process process, bool allowPending = false)
	{
		process.Refresh();
		if (process.HasExited)
		{
			throw new IOException("游戏已退出，请重新连接。");
		}
		nint mainWindowHandle = process.MainWindowHandle;
		if (mainWindowHandle == 0 || !Native.IsWindow(mainWindowHandle))
		{
			if (allowPending)
			{
				return 0;
			}
			throw new IOException("游戏进程已连接，窗口正在重建或尚未就绪；请返回游戏后重试。");
		}
		return mainWindowHandle;
	}

	public static RunningGame[] List()
	{
		LastProbeIssue = null;
		return Process.GetProcessesByName("osu!").Select(delegate(Process p)
		{
			try
			{
				string text = p.MainModule?.FileName;
				return (text != null) ? new RunningGame(p.Id, text) : null;
			}
			catch (Exception ex) when (((ex is Win32Exception || ex is InvalidOperationException) ? 1 : 0) != 0)
			{
				LastProbeIssue = "发现 osu!，但无法读取游戏窗口或路径；请检查进程权限和启动状态。";
				return (RunningGame)null;
			}
			finally
			{
				p.Dispose();
			}
		}).OfType<RunningGame>()
			.ToArray();
	}

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool OpenProcessToken(nint process, uint access, out nint token);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool GetTokenInformation(nint token, int cls, nint buffer, int size, out int needed);

	[DllImport("advapi32.dll")]
	private static extern nint GetSidSubAuthorityCount(nint sid);

	[DllImport("advapi32.dll")]
	private static extern nint GetSidSubAuthority(nint sid, uint index);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	private static int Integrity(Process process)
	{
		if (!OpenProcessToken(process.Handle, 8u, out var token))
		{
			throw new IOException("无法读取游戏权限；请使用相同权限等级运行。");
		}
		nint num = 0;
		try
		{
			GetTokenInformation(token, 25, 0, 0, out var needed);
			num = Marshal.AllocHGlobal(needed);
			if (!GetTokenInformation(token, 25, num, needed, out var _))
			{
				throw new IOException("无法确认游戏权限。");
			}
			nint sid = Marshal.ReadIntPtr(num);
			byte b = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
			return Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(b - 1)));
		}
		finally
		{
			if (num != 0)
			{
				Marshal.FreeHGlobal(num);
			}
			CloseHandle(token);
		}
	}

	public static void RequirePermission(Process game)
	{
		using Process process = Process.GetCurrentProcess();
		if (Integrity(game) > Integrity(process))
		{
			throw new IOException("osu! 权限高于 AutOsu；请以相同权限运行，软件不会自动提权。");
		}
	}

	public static Process Require(int? id, string expectedPath)
	{
		if (!id.HasValue)
		{
			throw new IOException("请先启动 osu!、进入单人选歌，并在路径与状态中选择游戏实例。");
		}
		Process processById;
		try
		{
			processById = Process.GetProcessById(id.Value);
		}
		catch (ArgumentException)
		{
			throw new IOException("游戏已退出，请重新连接。");
		}
		if (processById.HasExited || !string.Equals(processById.MainModule?.FileName, expectedPath, StringComparison.OrdinalIgnoreCase))
		{
			processById.Dispose();
			throw new IOException("游戏实例已改变，请重新连接。");
		}
		return processById;
	}
}
