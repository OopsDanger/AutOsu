using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal sealed class InputGuard : IDisposable, IAsyncDisposable
{
	private static InputGuard? current;

	private readonly MemoryMappedFile file;

	private readonly MemoryMappedViewAccessor view;

	private readonly Process child;

	private readonly object gate = new object();

	private bool disposed;

	public static async Task<InputGuard> CreateAsync(CancellationToken ct)
	{
		InputGuard guard = await Task.Run(() => new InputGuard());
		if (ct.IsCancellationRequested)
		{
			await guard.DisposeAsync();
			ct.ThrowIfCancellationRequested();
		}
		return guard;
	}

	public ValueTask DisposeAsync()
	{
		return new ValueTask(Task.Run((Action)Dispose));
	}

	public InputGuard()
	{
		string text = "Local\\AutOsu-input-" + Guid.NewGuid().ToString("N");
		file = MemoryMappedFile.CreateNew(text, 4096L);
		view = file.CreateViewAccessor();
		view.Write(8L, Stopwatch.GetTimestamp());
		ProcessStartInfo processStartInfo = new ProcessStartInfo(Environment.ProcessPath)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			WindowStyle = ProcessWindowStyle.Hidden
		};
		if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase))
		{
			processStartInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
		}
		string[] array = new string[3]
		{
			"--input-watchdog",
			Environment.ProcessId.ToString(),
			text
		};
		foreach (string item in array)
		{
			processStartInfo.ArgumentList.Add(item);
		}
		child = Process.Start(processStartInfo) ?? throw new IOException("输入监护无法启动。");
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (view.ReadInt32(0L) != 1)
		{
			if (child.HasExited || stopwatch.ElapsedMilliseconds > 3000)
			{
				Dispose();
				throw new IOException("输入监护未就绪；未发送输入。");
			}
			Thread.Sleep(10);
		}
		current = this;
	}

	internal static void RequireHealthy(bool alive, int stopped)
	{
		if (!alive || stopped != 0)
		{
			throw new IOException("输入监护已退出或已释放按键，必须重新运行队列。");
		}
	}

	public static void Heartbeat()
	{
		InputGuard inputGuard = current;
		if (inputGuard == null)
		{
			return;
		}
		lock (inputGuard.gate)
		{
			RequireHealthy(!inputGuard.disposed && !inputGuard.child.HasExited, inputGuard.disposed ? 1 : inputGuard.view.ReadInt32(4L));
			inputGuard.view.Write(8L, Stopwatch.GetTimestamp());
		}
	}

	public static void Before(ushort key, ushort scan, uint flags, bool down)
	{
		InputGuard inputGuard = current;
		if (inputGuard == null)
		{
			return;
		}
		if (down)
		{
			Heartbeat();
		}
		if (!down)
		{
			return;
		}
		lock (inputGuard.gate)
		{
			inputGuard.view.Write(32 + key * 4, (int)(scan | ((flags & 1) << 16) | 0x20000));
		}
	}

	public static void After(ushort key, bool down)
	{
		InputGuard inputGuard = current;
		if (inputGuard != null && !down)
		{
			lock (inputGuard.gate)
			{
				inputGuard.view.Write(32 + key * 4, 0);
			}
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			if (current == this)
			{
				current = null;
			}
			try
			{
				view.Write(4L, 1);
				if (!child.HasExited)
				{
					child.WaitForExit(1500);
				}
			}
			catch (InvalidOperationException)
			{
			}
			view.Dispose();
			file.Dispose();
			child.Dispose();
		}
	}

	public static void Watch(int parentId, string name)
	{
		using MemoryMappedFile memoryMappedFile = MemoryMappedFile.OpenExisting(name);
		MemoryMappedViewAccessor v = memoryMappedFile.CreateViewAccessor();
		try
		{
			Process parent = Process.GetProcessById(parentId);
			try
			{
				v.Write(0L, 1);
				Monitor(v, () => !parent.HasExited, delegate(ushort scan, bool extended)
				{
					Native.ReleaseScan(scan, extended);
				}, () => Stopwatch.GetElapsedTime(v.ReadInt64(8L)).TotalMilliseconds, delegate
				{
					Thread.Sleep(25);
				});
			}
			finally
			{
				if (parent != null)
				{
					((IDisposable)parent).Dispose();
				}
			}
		}
		finally
		{
			if (v != null)
			{
				((IDisposable)v).Dispose();
			}
		}
	}

	internal static void Monitor(MemoryMappedViewAccessor v, Func<bool> alive, Action<ushort, bool> release, Func<double> age, Action tick)
	{
		while (alive() && v.ReadInt32(4L) == 0)
		{
			bool flag = false;
			for (int i = 0; i < 256; i++)
			{
				flag |= (v.ReadInt32(32 + i * 4) & 0x20000) != 0;
			}
			if (flag && age() >= 1500.0)
			{
				break;
			}
			tick();
		}
		v.Write(4L, 1);
		for (int j = 0; j < 256; j++)
		{
			int num = v.ReadInt32(32 + j * 4);
			if (((uint)num & 0x20000u) != 0)
			{
				try
				{
					release((ushort)((uint)num & 0xFFFFu), (num & 0x10000) != 0);
				}
				catch
				{
				}
			}
		}
	}
}
