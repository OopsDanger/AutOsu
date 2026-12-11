using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Autosu.Core;

public sealed class TosuClient : IAsyncDisposable
{
	private CancellationTokenSource lifetime = new CancellationTokenSource();

	private GameSnapshot snapshot = new GameSnapshot(-1, "", Mods.None, 0.0, 0, 0, 0, 0, "", "", RawInput: true, -1.0, 0L);

	private Task? run;

	private int connections;

	private long websocketClockReceived;

	public string ClockSource { get; private set; } = "unavailable";


	public SongClock Clock { get; } = new SongClock();


	public GameSnapshot Snapshot => Volatile.Read(ref snapshot);

	public bool Connected => Volatile.Read(ref connections) == 2;

	public event Action<string>? Status;

	public void Start(Uri baseUri)
	{
		if (run == null)
		{
			if (!baseUri.IsLoopback)
			{
				throw new ArgumentException("只允许连接本机状态接口。");
			}
			Uri uri = new UriBuilder(baseUri)
			{
				Scheme = "http",
				Path = "/json/v2"
			}.Uri;
			run = Task.WhenAll(Receive(new Uri(baseUri, "/websocket/v2"), precise: false), Receive(new Uri(baseUri, "/websocket/v2/precise"), precise: true), ReceiveClock(uri));
		}
	}

	public async Task RestartAsync(Uri uri)
	{
		lifetime.Cancel();
		if (run != null)
		{
			await run;
		}
		lifetime.Dispose();
		lifetime = new CancellationTokenSource();
		run = null;
		connections = 0;
		snapshot = new GameSnapshot(-1, "", Mods.None, 0.0, 0, 0, 0, 0, "", "", RawInput: true, -1.0, 0L);
		Start(uri);
	}

	private async Task Receive(Uri uri, bool precise)
	{
		while (!lifetime.IsCancellationRequested)
		{
			bool connected = false;
			try
			{
				using ClientWebSocket socket = new ClientWebSocket();
				socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(10.0);
				await socket.ConnectAsync(uri, lifetime.Token);
				Interlocked.Increment(ref connections);
				connected = true;
				this.Status?.Invoke(precise ? "高频状态通道已连接" : "游戏状态已连接");
				byte[] buffer = new byte[32768];
				while (socket.State == WebSocketState.Open)
				{
					using MemoryStream body = new MemoryStream();
					WebSocketReceiveResult webSocketReceiveResult;
					do
					{
						webSocketReceiveResult = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), lifetime.Token);
						if (webSocketReceiveResult.MessageType == WebSocketMessageType.Close)
						{
							throw new IOException("状态接口断开。");
						}
						body.Write(buffer, 0, webSocketReceiveResult.Count);
						if (body.Length > 4000000)
						{
							throw new InvalidDataException("状态消息过大。");
						}
					}
					while (!webSocketReceiveResult.EndOfMessage);
					using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)body.ToArray(), default(JsonDocumentOptions));
					if (precise)
					{
						if (Get(jsonDocument.RootElement, "currentTime").ValueKind != JsonValueKind.Number)
						{
						}
					}
					else
					{
						Volatile.Write(ref snapshot, Parse(jsonDocument.RootElement));
					}
				}
			}
			catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex2) when (((ex2 is WebSocketException || ex2 is IOException || ex2 is JsonException || ex2 is InvalidOperationException || ex2 is FormatException) ? 1 : 0) != 0)
			{
				this.Status?.Invoke("状态连接等待重试：" + ex2.Message);
			}
			finally
			{
				if (connected)
				{
					Interlocked.Decrement(ref connections);
				}
			}
			try
			{
				await Task.Delay(1500, lifetime.Token);
			}
			catch (OperationCanceledException)
			{
				break;
			}
		}
	}

	private async Task ReceiveClock(Uri uri)
	{
		using HttpClient http = new HttpClient
		{
			Timeout = TimeSpan.FromMilliseconds(700.0),
			MaxResponseContentBufferSize = 4000000L
		};
		bool announced = false;
		while (!lifetime.IsCancellationRequested)
		{
			try
			{
				long num = Volatile.Read(ref websocketClockReceived);
				if (num == 0L || Stopwatch.GetElapsedTime(num).TotalMilliseconds > 100.0)
				{
					using JsonDocument jsonDocument = JsonDocument.Parse((ReadOnlyMemory<byte>)(await http.GetByteArrayAsync(uri, lifetime.Token)), default(JsonDocumentOptions));
					JsonElement jsonElement = Get(jsonDocument.RootElement, "beatmap", "time", "live");
					if (jsonElement.ValueKind == JsonValueKind.Number)
					{
						Clock.Update(jsonElement.GetDouble(), Parse(jsonDocument.RootElement), "v2 HTTP clock");
						ClockSource = "v2 HTTP clock";
						if (!announced)
						{
							announced = true;
							this.Status?.Invoke("歌曲时钟已连接（兼容 tosu v4.26.2）");
						}
					}
				}
				await Task.Delay(8, lifetime.Token);
			}
			catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex2) when (((ex2 is HttpRequestException || ex2 is JsonException || ex2 is TaskCanceledException || ex2 is IOException) ? 1 : 0) != 0)
			{
				try
				{
					await Task.Delay(500, lifetime.Token);
				}
				catch (OperationCanceledException)
				{
					break;
				}
			}
		}
	}

	public static GameSnapshot Parse(JsonElement root)
	{
		int num = ((Get(root, "state", "number").ValueKind == JsonValueKind.Number) ? ((int)Number(root, "state", "number")) : (-1));
		int num2 = ((Get(root, "profile", "userStatus", "number").ValueKind == JsonValueKind.Number) ? ((int)Number(root, "profile", "userStatus", "number")) : (-1));
		string[] play = ((num != 7) ? new string[1] { "play" } : new string[1] { "resultsScreen" });
		JsonElement jsonElement = Get(root, P(new string[1] { "accuracy" }));
		double value;
		bool flag = jsonElement.ValueKind == JsonValueKind.Number && jsonElement.TryGetDouble(out value) && double.IsFinite(value) && value >= 0.0 && value <= 100.0;
		int state = num;
		string hash = Text(root, "beatmap", "checksum");
		Mods mods = (Mods)Number(root, P(new string[2] { "mods", "number" }));
		double accuracy = Number(root, P(new string[1] { "accuracy" }));
		int n = (int)Number(root, P(new string[2] { "hits", "300" }));
		int n2 = (int)Number(root, P(new string[2] { "hits", "100" }));
		int n3 = (int)Number(root, P(new string[2] { "hits", "50" }));
		int misses = (int)Number(root, P(new string[2] { "hits", "0" }));
		string k = Text(root, "settings", "keybinds", "osu", "k1");
		string k2 = Text(root, "settings", "keybinds", "osu", "k2");
		bool rawInput = Get(root, "settings", "mouse", "rawInput").ValueKind != JsonValueKind.False;
		double sensitivity = ((Get(root, "settings", "mouse", "sensitivity").ValueKind == JsonValueKind.Number) ? Number(root, "settings", "mouse", "sensitivity") : (-1.0));
		long timestamp = Stopwatch.GetTimestamp();
		bool isOnline = num2 == 65793;
		int loginStatus = num2;
		int mode = ((Get(root, "settings", "mode", "number").ValueKind == JsonValueKind.Number) ? ((int)Number(root, "settings", "mode", "number")) : (-1));
		bool failed = num == 2 && Get(root, "play", "failed").ValueKind == JsonValueKind.True;
		GameSnapshot gameSnapshot = new GameSnapshot(state, hash, mods, accuracy, n, n2, n3, misses, k, k2, rawInput, sensitivity, timestamp, isOnline, loginStatus, mode, failed, Get(root, "game", "paused").ValueKind switch
		{
			JsonValueKind.True => true, 
			JsonValueKind.False => false, 
			_ => null, 
		}, Text(root, "folders", "game"), Text(root, "folders", "songs"), Number(root, "settings", "resolution", (Get(root, "settings", "resolution", "fullscreen").ValueKind == JsonValueKind.True) ? "widthFullscreen" : "width"), Number(root, "settings", "resolution", (Get(root, "settings", "resolution", "fullscreen").ValueKind == JsonValueKind.True) ? "heightFullscreen" : "height"), Get(root, "settings", "resolution", "fullscreen").ValueKind == JsonValueKind.True, ParseDisplay(root));
		JsonElement jsonElement2 = Get(root, "processId");
		gameSnapshot.ProcessId = ((jsonElement2.ValueKind == JsonValueKind.Number && jsonElement2.TryGetInt32(out var value2) && value2 > 0) ? new int?(value2) : null);
		GameSnapshot gameSnapshot2 = gameSnapshot;
		JsonValueKind valueKind = Get(root, "settings", "mouse", "rawInput").ValueKind;
		bool flag2 = valueKind - 5 <= JsonValueKind.Object;
		gameSnapshot2.MouseSettingsAvailable = flag2 && Get(root, "settings", "mouse", "sensitivity").ValueKind == JsonValueKind.Number;
		GameSnapshot gameSnapshot3 = gameSnapshot;
		gameSnapshot3.TabletEnabled = Get(root, "settings", "tablet", "enabled").ValueKind switch
		{
			JsonValueKind.True => true, 
			JsonValueKind.False => false, 
			_ => null, 
		};
		GameSnapshot gameSnapshot4 = gameSnapshot;
		gameSnapshot4.TabletConnected = Get(root, "settings", "tablet", "deviceConnected").ValueKind switch
		{
			JsonValueKind.True => true, 
			JsonValueKind.False => false, 
			_ => null, 
		};
		gameSnapshot.Client = LazerTelemetry.Client(root);
		gameSnapshot.Lazer = ((LazerTelemetry.Client(root) == GameClientKind.Lazer) ? LazerTelemetry.Parse(root) : null);
		gameSnapshot.Title = Text(root, "beatmap", "title");
		gameSnapshot.Difficulty = Text(root, "beatmap", "version");
		GameSnapshot gameSnapshot5 = gameSnapshot;
		bool flag3 = ((num == 2 || num == 7) ? true : false);
		gameSnapshot5.JudgementsAvailable = flag3 && flag && Count("300") && Count("100") && Count("50") && Count("0");
		JsonElement jsonElement3 = Get(root, "beatmap", "time", "live");
		gameSnapshot.LiveTime = ((jsonElement3.ValueKind == JsonValueKind.Number && jsonElement3.TryGetDouble(out var value3) && double.IsFinite(value3)) ? new double?(value3) : null);
		GameSnapshot gameSnapshot6 = gameSnapshot;
		if (gameSnapshot6.Client == GameClientKind.Lazer)
		{
			int? num3 = gameSnapshot6.Lazer?.ModBits;
			if (num3.HasValue)
			{
				int valueOrDefault = num3.GetValueOrDefault();
				return gameSnapshot6 with
				{
					Mods = (Mods)valueOrDefault
				};
			}
		}
		return gameSnapshot6;
		bool Count(string name)
		{
			JsonElement jsonElement4 = Get(root, P(new string[2] { "hits", name }));
			if (jsonElement4.ValueKind == JsonValueKind.Number && jsonElement4.TryGetInt32(out var value4))
			{
				return value4 >= 0;
			}
			return false;
		}
		string[] P(string[] tail)
		{
			return play.Concat(tail).ToArray();
		}
	}

	private static DisplaySettings ParseDisplay(JsonElement root)
	{
		bool valueOrDefault = Bool("layoutReady").GetValueOrDefault();
		return new DisplaySettings(Bool("fullscreen"), Number(root, "settings", "resolution", "width"), Number(root, "settings", "resolution", "height"), Number(root, "settings", "resolution", "widthFullscreen"), Number(root, "settings", "resolution", "heightFullscreen"), valueOrDefault ? Bool("letterboxing") : null, valueOrDefault ? Optional("letterboxPositionX") : null, valueOrDefault ? Optional("letterboxPositionY") : null, (int)Number(root, "settings", "resolution", "layoutSchema"), valueOrDefault ? ((long)Number(root, "settings", "resolution", "layoutReadAt")) : 0);
		bool? Bool(string key)
		{
			return Get(root, "settings", "resolution", key).ValueKind switch
			{
				JsonValueKind.True => true, 
				JsonValueKind.False => false, 
				_ => null, 
			};
		}
		double? Optional(string key)
		{
			JsonElement jsonElement = Get(root, "settings", "resolution", key);
			if (jsonElement.ValueKind != JsonValueKind.Number)
			{
				return null;
			}
			return jsonElement.GetDouble();
		}
	}

	private static JsonElement Get(JsonElement root, params string[] path)
	{
		foreach (string propertyName in path)
		{
			if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(propertyName, out root))
			{
				return default(JsonElement);
			}
		}
		return root;
	}

	private static double Number(JsonElement root, params string[] path)
	{
		JsonElement jsonElement = Get(root, path);
		if (jsonElement.ValueKind != JsonValueKind.Number)
		{
			return 0.0;
		}
		return jsonElement.GetDouble();
	}

	private static string Text(JsonElement root, params string[] path)
	{
		JsonElement jsonElement = Get(root, path);
		if (jsonElement.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return jsonElement.GetString() ?? "";
	}

	public async ValueTask DisposeAsync()
	{
		lifetime.Cancel();
		if (run != null)
		{
			await run;
		}
		lifetime.Dispose();
	}
}
