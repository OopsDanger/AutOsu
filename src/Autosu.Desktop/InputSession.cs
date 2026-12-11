using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class InputSession : IDisposable
{
	private readonly object gate = new object();

	private readonly ushort[] keys;

	private readonly HitKeyUsage usage;

	private readonly IInputSink sink;

	private readonly Action? beforeDispatch;

	private readonly Action<string>? stage;

	private int current;

	private bool stopped;

	public CursorOwnership? Ownership { get; }

	public event Action<int>? Released;

	public event Action<Vec>? Moved;

	public InputSession(string k1, string k2, nint layout = 0, IInputSink? sink = null, Action? beforeDispatch = null, Action<string>? stage = null, HitKeyUsage usage = HitKeyUsage.Alternate)
	{
		this.usage = usage.Validate();
		this.sink = sink ?? new NativeInputSink(layout);
		this.beforeDispatch = beforeDispatch;
		this.stage = stage;
		Ownership = ((this.sink is ICursorReadback cursorReadback) ? new CursorOwnership(cursorReadback.ReadCursor) : null);
		keys = new ushort[2]
		{
			Native.VirtualKey(k1),
			Native.VirtualKey(k2)
		};
		if (keys[0] == keys[1] && usage == HitKeyUsage.Alternate)
		{
			throw new ArgumentException("两个击打键不能相同。");
		}
	}

	public void Apply(Vec screen, int desired, CancellationToken token)
	{
		lock (gate)
		{
			if (stopped || token.IsCancellationRequested)
			{
				return;
			}
			stage?.Invoke("cursor ownership read");
			Ownership?.BeforeMove();
			beforeDispatch?.Invoke();
			stage?.Invoke("SendInput cursor");
			sink.Move(screen);
			stage?.Invoke("cursor dispatch callbacks");
			Ownership?.Sent(screen);
			this.Moved?.Invoke(screen);
			int num = usage.ForcedSide();
			if (num >= 0)
			{
				desired = ((num == 0) ? (desired & 1) : (desired & 2));
			}
			for (int i = 0; i < 2; i++)
			{
				if (((desired ^ current) & (1 << i)) != 0)
				{
					if ((desired & (1 << i)) != 0)
					{
						beforeDispatch?.Invoke();
					}
					stage?.Invoke("SendInput key");
					sink.Key(keys[i], (desired & (1 << i)) != 0);
					stage?.Invoke("key dispatch callbacks");
					current = (current & ~(1 << i)) | (desired & (1 << i));
				}
			}
		}
	}

	public void Apply(Vec screen, KeyUpdate update, CancellationToken token, Action<KeyDispatch> sent)
	{
		lock (gate)
		{
			if (stopped || token.IsCancellationRequested)
			{
				return;
			}
			stage?.Invoke("cursor ownership read");
			Ownership?.BeforeMove();
			beforeDispatch?.Invoke();
			stage?.Invoke("SendInput cursor");
			sink.Move(screen);
			stage?.Invoke("cursor dispatch callbacks");
			Ownership?.Sent(screen);
			this.Moved?.Invoke(screen);
			foreach (KeyDispatch change in update.Changes)
			{
				if (stopped || token.IsCancellationRequested)
				{
					break;
				}
				int num = usage.ForcedSide();
				if (num >= 0 && change.Side != num)
				{
					throw new IOException("击打键用法只允许一个键，已停止输入。");
				}
				if (change.Down)
				{
					beforeDispatch?.Invoke();
				}
				stage?.Invoke("SendInput key");
				sink.Key(keys[change.Side], change.Down);
				stage?.Invoke("key dispatch callbacks");
				int num2 = 1 << change.Side;
				current = (change.Down ? (current | num2) : (current & ~num2));
				sent(change);
			}
		}
	}

	public void Release()
	{
		lock (gate)
		{
			List<Exception> list = new List<Exception>();
			for (int i = 0; i < 2; i++)
			{
				if ((current & (1 << i)) != 0)
				{
					try
					{
						sink.Key(keys[i], down: false);
						current &= ~(1 << i);
						this.Released?.Invoke(i);
					}
					catch (Exception item)
					{
						list.Add(item);
					}
				}
			}
			if (list.Count > 0)
			{
				throw new AggregateException("软件持键释放未确认，输入监护将继续处理。", list);
			}
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			stopped = true;
			Release();
		}
	}
}
