using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal sealed class SessionLog : IDisposable
{
	private sealed record Work(LogEntry? Entry = null, string? Fault = null, TaskCompletionSource<bool>? Barrier = null);

	private static readonly JsonSerializerOptions SafeJson = new JsonSerializerOptions
	{
		WriteIndented = true,
		NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
	};

	private readonly Channel<Work> channel = Channel.CreateBounded<Work>(new BoundedChannelOptions(4096)
	{
		SingleReader = true,
		FullMode = BoundedChannelFullMode.Wait
	});

	private readonly string primary;

	private readonly string fallback;

	private readonly Action<string, string, bool> write;

	private readonly long limit;

	private readonly Queue<LogEntry> recent = new Queue<LogEntry>();

	private readonly Dictionary<string, string> unsavedFaults = new Dictionary<string, string>();

	private readonly Dictionary<(string Stage, string Type, string Message), string> faultIds = new Dictionary<(string, string, string), string>();

	private string? overflowFaultId;

	private readonly Task worker;

	private volatile bool available;

	private volatile bool disposed;

	private int part;

	private int dropped;

	private long bytes;

	public string SessionId { get; } = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);


	public string? DirectoryPath { get; private set; }

	public bool IsFallback => DirectoryPath == fallback;

	public bool Available => available;

	public int DroppedEvents => Volatile.Read(ref dropped);

	public event Action? StorageChanged;

	private static string Short(string text)
	{
		if (text.Length > 4096)
		{
			return text.Substring(0, 4096) + " [truncated]";
		}
		return text;
	}

	public SessionLog(string executableDirectory, string userDirectory, Action<string, string, bool>? storage = null, long fileLimit = 20971520L)
	{
		primary = Path.GetFullPath(Path.Combine(executableDirectory, "logs"));
		fallback = Path.GetFullPath(Path.Combine(userDirectory, "logs"));
		write = storage ?? new Action<string, string, bool>(WriteFile);
		limit = fileLimit;
		worker = Task.Run((Func<Task?>)Pump);
		Event("Info", "startup", "Session started", new
		{
			Version = AppVersion.Display,
			SessionId = SessionId
		});
	}

	private static void WriteFile(string path, string text, bool append)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		using FileStream fileStream = new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
		byte[] array = Encoding.UTF8.GetBytes(text);
		fileStream.Write(array);
		fileStream.Flush(flushToDisk: true);
	}

	internal static object? Clean(object? value)
	{
		if (value == null)
		{
			return null;
		}
		return Visit(JsonSerializer.SerializeToNode(value, SafeJson));
		static JsonNode? Visit(JsonNode? n)
		{
			string value2;
			if (n is JsonObject jsonObject)
			{
				string[] array = jsonObject.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> x) => x.Key).ToArray();
				foreach (string propertyName in array)
				{
					JsonNode? jsonNode = jsonObject[propertyName];
					JsonNode jsonNode2 = Visit(jsonNode);
					if (jsonNode != jsonNode2)
					{
						jsonObject[propertyName] = jsonNode2;
					}
				}
			}
			else if (n is JsonArray jsonArray)
			{
				for (int j = 0; j < jsonArray.Count; j++)
				{
					JsonNode? jsonNode3 = jsonArray[j];
					JsonNode jsonNode4 = Visit(jsonNode3);
					if (jsonNode3 != jsonNode4)
					{
						jsonArray[j] = jsonNode4;
					}
				}
			}
			else if (n is JsonValue jsonValue && jsonValue.TryGetValue<string>(out value2))
			{
				return JsonValue.Create(ResultStore.Redact(value2));
			}
			return n;
		}
	}

	public void Event(string level, string stage, string message, object? data = null)
	{
		if (!disposed)
		{
			LogEntry logEntry = new LogEntry(DateTimeOffset.Now, level, stage, Short(ResultStore.Redact(message)), Clean(data));
			Remember(logEntry);
			if (!channel.Writer.TryWrite(new Work(logEntry)))
			{
				Interlocked.Increment(ref dropped);
			}
		}
	}

	private void Remember(LogEntry e)
	{
		lock (recent)
		{
			recent.Enqueue(e);
			while (recent.Count > 200)
			{
				recent.Dequeue();
			}
		}
	}

	public string Fault(Exception error, string stage, object? data = null)
	{
		lock (faultIds)
		{
			(string, string, string) key = (stage, error.GetType().FullName ?? error.GetType().Name, Short(ResultStore.Redact(error.Message)));
			if (faultIds.TryGetValue(key, out string value))
			{
				return value;
			}
			if (faultIds.Count >= 31)
			{
				Interlocked.Increment(ref dropped);
				if (overflowFaultId != null)
				{
					return overflowFaultId;
				}
				error = new IOException("Session fault snapshot limit reached; additional incidents remain suppressed.");
				stage = "fault-limit";
			}
			string text = Guid.NewGuid().ToString("N").Substring(0, 12);
			if (faultIds.Count >= 31)
			{
				overflowFaultId = text;
			}
			else
			{
				faultIds[key] = text;
			}
			List<object> list = new List<object>();
			Exception ex = error;
			while (ex != null && list.Count < 8)
			{
				list.Add(new
				{
					Type = ex.GetType().Name,
					Message = Short(ResultStore.Redact(ex.Message))
				});
				ex = ex.InnerException;
			}
			LogEntry logEntry = new LogEntry(DateTimeOffset.Now, "Error", stage, Short(ResultStore.Redact(error.Message)), Clean(data), text);
			Remember(logEntry);
			LogEntry[] array;
			lock (recent)
			{
				array = recent.ToArray();
			}
			string value2 = JsonSerializer.Serialize(new
			{
				SchemaVersion = 1,
				Version = AppVersion.Display,
				SessionId = SessionId,
				FaultId = text,
				At = logEntry.At,
				Stage = stage,
				Errors = list,
				Data = Clean(data),
				Recent = array
			}, App.JsonOptions);
			lock (unsavedFaults)
			{
				if (unsavedFaults.Count >= 64)
				{
					unsavedFaults.Remove(unsavedFaults.Keys.First());
					Interlocked.Increment(ref dropped);
				}
				unsavedFaults[text] = value2;
			}
			if (!channel.Writer.TryWrite(new Work(logEntry, text)))
			{
				Interlocked.Increment(ref dropped);
			}
			return text;
		}
	}

	public Task<bool> FlushAsync()
	{
		if (disposed)
		{
			return Task.FromResult(result: false);
		}
		TaskCompletionSource<bool> barrier = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		return Enqueue();
		async Task<bool> Enqueue()
		{
			_ = 2;
			try
			{
				await channel.Writer.WriteAsync(new Work(null, null, barrier)).AsTask().WaitAsync(TimeSpan.FromSeconds(3.0));
				bool flag = await Task.WhenAny(barrier.Task, worker, Task.Delay(3000)) == barrier.Task;
				if (flag)
				{
					flag = await barrier.Task;
				}
				return flag;
			}
			catch (Exception ex) when (((ex is ChannelClosedException || ex is TimeoutException) ? 1 : 0) != 0)
			{
				return false;
			}
		}
	}

	private bool Store(string name, string text, bool append)
	{
		bool flag = available;
		string directoryPath = DirectoryPath;
		foreach (string item in new string[2]
		{
			DirectoryPath ?? primary,
			fallback
		}.Distinct())
		{
			try
			{
				write(Path.Combine(item, name), text, append);
				DirectoryPath = item;
				available = true;
				if (!flag || directoryPath != item)
				{
					PublishStorageChange();
				}
				return true;
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException) ? 1 : 0) != 0)
			{
				available = false;
			}
		}
		if (flag)
		{
			PublishStorageChange();
		}
		return false;
	}

	private void PublishStorageChange()
	{
		try
		{
			this.StorageChanged?.Invoke();
		}
		catch (InvalidOperationException)
		{
		}
	}

	private bool Append(string line)
	{
		int byteCount = Encoding.UTF8.GetByteCount(line);
		if (byteCount > limit)
		{
			line = JsonSerializer.Serialize(new
			{
				At = DateTimeOffset.Now,
				Stage = "logging",
				Message = "Session record truncated; fault snapshot retains its context"
			}) + Environment.NewLine;
			byteCount = Encoding.UTF8.GetByteCount(line);
		}
		if (bytes + byteCount > limit)
		{
			part++;
			bytes = 0L;
		}
		bool num = Store($"session-{SessionId}-{part:D3}.log", line, append: true);
		if (num)
		{
			bytes += byteCount;
		}
		return num;
	}

	private async Task Pump()
	{
		await foreach (Work item in channel.Reader.ReadAllAsync())
		{
			LogEntry entry = item.Entry;
			if ((object)entry != null)
			{
				string line = JsonSerializer.Serialize(entry, new JsonSerializerOptions
				{
					WriteIndented = false
				}) + Environment.NewLine;
				Append(line);
			}
			if (item.Fault == null && item.Barrier == null)
			{
				continue;
			}
			bool flag = true;
			KeyValuePair<string, string>[] array;
			lock (unsavedFaults)
			{
				array = unsavedFaults.ToArray();
			}
			KeyValuePair<string, string>[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				KeyValuePair<string, string> keyValuePair = array2[i];
				if (Store($"fault-{SessionId}-{keyValuePair.Key}.json", keyValuePair.Value, append: false))
				{
					lock (unsavedFaults)
					{
						unsavedFaults.Remove(keyValuePair.Key);
					}
				}
				else
				{
					flag = false;
				}
			}
			if (item.Barrier != null)
			{
				string line2 = JsonSerializer.Serialize(new
				{
					At = DateTimeOffset.Now,
					Level = "Info",
					Stage = "flush",
					DroppedEvents = DroppedEvents
				}) + Environment.NewLine;
				flag = Append(line2) && flag;
				item.Barrier.TrySetResult(flag);
			}
		}
	}

	public LogEntry[] MemorySnapshot()
	{
		lock (recent)
		{
			return recent.ToArray();
		}
	}

	public void Dispose()
	{
		if (disposed)
		{
			return;
		}
		Event("Info", "shutdown", "Session ended");
		try
		{
			FlushAsync().Wait(TimeSpan.FromSeconds(2.0));
		}
		catch (AggregateException)
		{
		}
		disposed = true;
		channel.Writer.TryComplete();
		try
		{
			worker.Wait(TimeSpan.FromSeconds(2.0));
		}
		catch (AggregateException)
		{
		}
	}
}
