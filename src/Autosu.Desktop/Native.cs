using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class Native
{
	internal struct Point
	{
		public int X;

		public int Y;
	}

	internal struct Rect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private struct Input
	{
		public uint Type;

		public InputUnion Data;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct InputUnion
	{
		[FieldOffset(0)]
		public MouseInput Mouse;

		[FieldOffset(0)]
		public KeyboardInput Keyboard;
	}

	private struct MouseInput
	{
		public int X;

		public int Y;

		public uint Data;

		public uint Flags;

		public uint Time;

		public nuint Extra;
	}

	private struct KeyboardInput
	{
		public ushort Key;

		public ushort Scan;

		public uint Flags;

		public uint Time;

		public nuint Extra;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint count, Input[] inputs, int size);

	[DllImport("user32.dll")]
	internal static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	internal static extern bool SetForegroundWindow(nint window);

	[DllImport("user32.dll")]
	internal static extern bool GetClientRect(nint window, out Rect rect);

	[DllImport("user32.dll")]
	internal static extern bool IsIconic(nint window);

	[DllImport("user32.dll")]
	internal static extern bool IsWindow(nint window);

	[DllImport("user32.dll")]
	internal static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll")]
	internal static extern bool ClientToScreen(nint window, ref Point point);

	[DllImport("user32.dll")]
	internal static extern bool GetCursorPos(out Point point);

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int metric);

	[DllImport("user32.dll")]
	internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

	[DllImport("user32.dll")]
	internal static extern bool UnregisterHotKey(nint window, int id);

	[DllImport("user32.dll")]
	internal static extern short GetAsyncKeyState(int key);

	[DllImport("user32.dll")]
	private static extern uint MapVirtualKeyW(uint key, uint type);

	[DllImport("user32.dll")]
	private static extern uint MapVirtualKeyExW(uint key, uint type, nint layout);

	[DllImport("user32.dll")]
	internal static extern bool ShowWindow(nint window, int command);

	[DllImport("winmm.dll")]
	internal static extern uint timeBeginPeriod(uint period);

	[DllImport("winmm.dll")]
	internal static extern uint timeEndPeriod(uint period);

	private static void Send(Input input)
	{
		if (SendInput(1u, new Input[1] { input }, Marshal.SizeOf<Input>()) != 1)
		{
			throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows 拒绝输入；请确认客户端与软件权限等级一致。");
		}
	}

	internal static (ushort Key, ushort Scan, uint Flags) EncodeKey(ushort key, bool down, nint layout = 0)
	{
		uint num = ((layout == 0) ? MapVirtualKeyW(key, 4u) : MapVirtualKeyExW(key, 4u, layout));
		if (num == 0)
		{
			throw new NotSupportedException($"无法映射键位 {key} 的扫描码。");
		}
		bool flag = (num & 0xFF00) == 57344;
		if (!flag)
		{
			bool flag2;
			switch (key)
			{
			case 33:
			case 34:
			case 35:
			case 36:
			case 37:
			case 38:
			case 39:
			case 40:
			case 44:
			case 45:
			case 46:
			case 91:
			case 92:
			case 93:
			case 111:
			case 144:
			case 163:
			case 165:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		bool flag3 = flag;
		return (Key: 0, Scan: (ushort)(num & 0xFFu), Flags: 8u | ((!down) ? 2u : 0u) | (flag3 ? 1u : 0u));
	}

	internal static void Key(ushort key, bool down, nint layout = 0)
	{
		(ushort, ushort, uint) tuple = EncodeKey(key, down, layout);
		InputGuard.Before(key, tuple.Item2, tuple.Item3, down);
		Input input = default(Input);
		input.Type = 1u;
		input.Data = new InputUnion
		{
			Keyboard = new KeyboardInput
			{
				Key = tuple.Item1,
				Scan = tuple.Item2,
				Flags = tuple.Item3
			}
		};
		Send(input);
		InputGuard.After(key, down);
	}

	internal static void Unicode(char c, bool down)
	{
		InputGuard.Heartbeat();
		Input input = default(Input);
		input.Type = 1u;
		input.Data = new InputUnion
		{
			Keyboard = new KeyboardInput
			{
				Scan = c,
				Flags = (down ? 4u : 6u)
			}
		};
		Send(input);
	}

	internal static void Move(Vec screen)
	{
		InputGuard.Heartbeat();
		int systemMetrics = GetSystemMetrics(76);
		int systemMetrics2 = GetSystemMetrics(77);
		int systemMetrics3 = GetSystemMetrics(78);
		int systemMetrics4 = GetSystemMetrics(79);
		Input input = default(Input);
		input.Type = 0u;
		input.Data = new InputUnion
		{
			Mouse = new MouseInput
			{
				X = (int)Math.Round((screen.X - (double)systemMetrics) * 65535.0 / (double)Math.Max(1, systemMetrics3 - 1)),
				Y = (int)Math.Round((screen.Y - (double)systemMetrics2) * 65535.0 / (double)Math.Max(1, systemMetrics4 - 1)),
				Flags = 49153u
			}
		};
		Send(input);
	}

	internal static void ReleaseScan(ushort scan, bool extended)
	{
		Input input = default(Input);
		input.Type = 1u;
		input.Data = new InputUnion
		{
			Keyboard = new KeyboardInput
			{
				Scan = scan,
				Flags = (0xAu | (extended ? 1u : 0u))
			}
		};
		Send(input);
	}

	internal static Vec ActualCursor(Func<(bool Success, Vec Point)>? read = null)
	{
		(bool, Vec) tuple = read?.Invoke() ?? Read();
		if (!tuple.Item1 || !tuple.Item2.IsFinite)
		{
			throw new IOException("无法读取实际光标位置，已停止输入；请检查游戏焦点与桌面状态。");
		}
		return tuple.Item2;
		static (bool Success, Vec Point) Read()
		{
			Point point;
			return (Success: GetCursorPos(out point), Point: new Vec(point.X, point.Y));
		}
	}

	internal static ushort VirtualKey(string name)
	{
		if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
		{
			return char.ToUpperInvariant(name[0]);
		}
		ushort num;
		switch (name.ToUpperInvariant())
		{
		case "SPACE":
			num = 32;
			break;
		case "LEFTSHIFT":
		case "LSHIFTKEY":
			num = 160;
			break;
		case "RSHIFTKEY":
		case "RIGHTSHIFT":
			num = 161;
			break;
		case "LEFTCONTROL":
			num = 162;
			break;
		case "RIGHTCONTROL":
			num = 163;
			break;
		case "UP":
			num = 38;
			break;
		case "DOWN":
			num = 40;
			break;
		case "LEFT":
			num = 37;
			break;
		case "RIGHT":
			num = 39;
			break;
		default:
			num = 0;
			break;
		}
		ushort num2 = num;
		if (num2 != 0)
		{
			return num2;
		}
		string text = name.Replace("LShiftKey", "LeftShift", StringComparison.OrdinalIgnoreCase).Replace("RShiftKey", "RightShift", StringComparison.OrdinalIgnoreCase).Replace("LControlKey", "LeftCtrl", StringComparison.OrdinalIgnoreCase)
			.Replace("RControlKey", "RightCtrl", StringComparison.OrdinalIgnoreCase);
		try
		{
			if (new KeyConverter().ConvertFromInvariantString(text) is Key key)
			{
				int num3 = KeyInterop.VirtualKeyFromKey(key);
				if ((num3 == 120 || num3 == 123) ? true : false)
				{
					throw new NotSupportedException("F9 和 F12 是队列控制键，请使用其他击打键。");
				}
				if (num3 > 0 && num3 < 256)
				{
					return (ushort)num3;
				}
			}
		}
		catch (Exception ex) when (((ex is FormatException || ex is ArgumentException) ? 1 : 0) != 0)
		{
		}
		throw new NotSupportedException("无法识别击打键 " + name + "；请在游戏中设置有效的键盘击打键。");
	}
}
