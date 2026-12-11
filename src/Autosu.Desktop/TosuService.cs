using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class TosuService
{
	public const int DefaultPollRate = 4;

	public const int MinimumPollRate = 2;

	public const int MaximumPollRate = 50;

	private static int? ownedPort;

	private static int? ownedPid;

	private static int? targetPid;

	private static string? ownedPath;

	private static long? ownedStartTicks;

	public static string BuildConfiguration(int port, int precisePollRateMs)
	{
		int value = Math.Clamp(precisePollRateMs, 2, 50);
		return $"ENABLE_AUTOUPDATE=false\r\nOPEN_DASHBOARD_ON_STARTUP=false\r\nDEBUG_LOG=false\r\nCALCULATE_PP=false\r\nENABLE_KEY_OVERLAY=true\r\nENABLE_INGAME_OVERLAY=false\r\nPOLL_RATE=100\r\nPRECISE_DATA_POLL_RATE={value}\r\nSERVER_IP=127.0.0.1\r\nSERVER_PORT={port}\r\nALLOWED_IPS=127.0.0.1,localhost";
	}

	internal static string MissingReaderMessage(string expected)
	{
		string baseDirectory = AppContext.BaseDirectory;
		string path = Path.GetDirectoryName(expected) ?? expected;
		string value;
		try
		{
			value = ((!Directory.Exists(path)) ? "vendor\\tosu 目录不存在" : $"vendor\\tosu 目录里只有 {Directory.GetFiles(path).Length} 个文件");
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException) ? 1 : 0) != 0)
		{
			value = "vendor\\tosu 目录无法读取（可能被防护软件拦截）";
		}
		string value2 = ((baseDirectory.Contains("\\Temp\\", StringComparison.OrdinalIgnoreCase) || baseDirectory.Contains("INetCache", StringComparison.OrdinalIgnoreCase)) ? "当前像是直接在压缩包预览里运行的，请先完整解压到普通文件夹。" : "");
		return $"缺少自带 tosu：程序目录是 {baseDirectory.TrimEnd(Path.DirectorySeparatorChar)}；{value}；期望文件 {expected}。请完整解压分发包（不要只拿出 exe），并检查是否被防护软件隔离。{value2}";
	}

	public static bool Healthy(int port, string game, int? processId = null)
	{
		try
		{
			using HttpClient httpClient = new HttpClient
			{
				Timeout = TimeSpan.FromMilliseconds(800.0)
			};
			using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)httpClient.GetByteArrayAsync($"http://127.0.0.1:{port}/json/v2").GetAwaiter().GetResult(), default(JsonDocumentOptions));
			return Compatible(TosuClient.Parse(jsonDocument.RootElement), game, processId, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	public static bool Compatible(GameSnapshot snapshot, string game, int? processId, long nowUnixMs)
	{
		if (processId.HasValue && snapshot.ProcessId != processId)
		{
			return false;
		}
		if (!string.IsNullOrEmpty(game) && !DetectionPolicy.SameDirectory(Path.GetDirectoryName(game), snapshot.GameFolder))
		{
			return false;
		}
		int result;
		switch (snapshot.Client)
		{
		case GameClientKind.Stable:
		{
			DisplaySettings display = snapshot.Display;
			return (object)display != null && display.Schema == 1 && display.ReadAt > 0 && display.Letterboxing.HasValue && Math.Abs(nowUnixMs - display.ReadAt) < 1500 && snapshot.State >= 0 && snapshot.K1.Length > 0 && snapshot.K2.Length > 0;
		}
		case GameClientKind.Lazer:
		{
			LazerTelemetry lazer = snapshot.Lazer;
			if ((object)lazer != null && lazer.Version == "2026.1117.0" && lazer.PlayerActive.HasValue)
			{
				LazerNavigation navigation = lazer.Navigation;
				if ((object)navigation != null && navigation.Schema == 1 && snapshot.State >= 0 && snapshot.ProcessId > 0)
				{
					result = ((!snapshot.TabletEnabled.GetValueOrDefault() || snapshot.TabletConnected.HasValue) ? 1 : 0);
					goto IL_017b;
				}
			}
			result = 0;
			goto IL_017b;
		}
		default:
			{
				return false;
			}
			IL_017b:
			return (byte)result != 0;
		}
	}

	public static bool IsOwnedExecutable(string? executablePath, string? ownedPath)
	{
		if (string.IsNullOrWhiteSpace(executablePath) || string.IsNullOrWhiteSpace(ownedPath))
		{
			return false;
		}
		try
		{
			return string.Equals(Path.GetFullPath(executablePath), Path.GetFullPath(ownedPath), StringComparison.OrdinalIgnoreCase);
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	internal static bool OwnsProcess(bool exited, string? executable, long started, string? expected, long? expectedStart)
	{
		if (!exited && expectedStart.HasValue)
		{
			long valueOrDefault = expectedStart.GetValueOrDefault();
			if (started == valueOrDefault)
			{
				return IsOwnedExecutable(executable, expected);
			}
		}
		return false;
	}

	public static (int Port, string Message) Ensure(int requested, string game, int? processId = null, int precisePollRateMs = 4)
	{
		if (Healthy(requested, game, processId))
		{
			return (Port: requested, Message: "已核验本机布局兼容服务与游戏实例。");
		}
		int? num = ownedPid;
		if (num.HasValue && targetPid != processId)
		{
			StopOwned();
		}
		int? num2 = ownedPid;
		if (num2.HasValue)
		{
			int valueOrDefault = num2.GetValueOrDefault();
			try
			{
				using Process process = Process.GetProcessById(valueOrDefault);
				num2 = ownedPort;
				if (num2.HasValue)
				{
					int valueOrDefault2 = num2.GetValueOrDefault();
					if (OwnsProcess(process.HasExited, process.MainModule?.FileName, process.StartTime.ToUniversalTime().Ticks, ownedPath, ownedStartTicks))
					{
						return (Port: valueOrDefault2, Message: "自带状态服务正在准备。");
					}
				}
			}
			catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
			{
			}
		}
		string text = Path.Combine(AppContext.BaseDirectory, "vendor", "tosu", "tosu.exe");
		if (!File.Exists(text))
		{
			throw new FileNotFoundException(MissingReaderMessage(text));
		}
		int num3 = requested;
		try
		{
			TcpListener tcpListener = new TcpListener(IPAddress.Loopback, requested);
			tcpListener.Start();
			tcpListener.Stop();
		}
		catch (SocketException)
		{
			TcpListener tcpListener2 = new TcpListener(IPAddress.Loopback, 0);
			tcpListener2.Start();
			num3 = ((IPEndPoint)tcpListener2.LocalEndpoint).Port;
			tcpListener2.Stop();
		}
		string path = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(text))).Substring(0, 12);
		string text2 = Path.Combine(App.DataDirectory, "service", path, num3.ToString());
		Directory.CreateDirectory(text2);
		string text3 = Path.Combine(text2, "tosu.exe");
		if (!File.Exists(text3))
		{
			File.Copy(text, text3);
		}
		string text4 = BuildConfiguration(num3, precisePollRateMs);
		string path2 = Path.Combine(text2, "tosu.env");
		if (!File.Exists(path2) || File.ReadAllText(path2) != text4)
		{
			File.WriteAllText(path2, text4);
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo(text3)
		{
			WorkingDirectory = text2,
			UseShellExecute = false,
			CreateNoWindow = true,
			WindowStyle = ProcessWindowStyle.Hidden
		};
		if (processId.HasValue)
		{
			int valueOrDefault3 = processId.GetValueOrDefault();
			processStartInfo.Environment["AUTOSU_TARGET_PID"] = valueOrDefault3.ToString(CultureInfo.InvariantCulture);
		}
		processStartInfo.Environment["PKG_NATIVE_CACHE_PATH"] = Path.Combine(App.DataDirectory, "service-native");
		using Process process2 = Process.Start(processStartInfo) ?? throw new IOException("tosu 无法启动；检查目录权限及防护软件记录。");
		ownedPort = num3;
		ownedPid = process2.Id;
		ownedPath = text3;
		ownedStartTicks = process2.StartTime.ToUniversalTime().Ticks;
		targetPid = processId;
		return (Port: num3, Message: "自带 tosu 已启动，仅监听本机；正在等待客户端状态。");
	}

	public static void StopOwned()
	{
		int? num = ownedPid;
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			string text = ownedPath;
			if (text != null)
			{
				try
				{
					using Process process = Process.GetProcessById(valueOrDefault);
					if (OwnsProcess(process.HasExited, process.MainModule?.FileName, process.StartTime.ToUniversalTime().Ticks, text, ownedStartTicks))
					{
						process.Kill();
					}
				}
				catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
				{
					AppLog.Info("service-stop", "Owned service could not be closed", new
					{
						Kind = ex.GetType().Name
					});
				}
			}
		}
		ownedPid = null;
		ownedPath = null;
		ownedStartTicks = null;
		ownedPort = null;
		targetPid = null;
	}

	public static string Start(int port)
	{
		return Ensure(port, "").Message;
	}
}
