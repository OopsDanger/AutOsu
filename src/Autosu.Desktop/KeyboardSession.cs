using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class KeyboardSession : IDisposable
{
	private readonly object gate = new object();

	private readonly ushort[] keys;

	private readonly IKeyboardSink sink;

	private readonly Func<ushort, bool> userHeld;

	private readonly bool[] owned = new bool[2];

	private bool stopped;

	private readonly HitKeyUsage usage;

	public event Action<int>? Released;

	public KeyboardSession(string k1, string k2, IKeyboardSink sink, Func<ushort, bool> userHeld, HitKeyUsage usage = HitKeyUsage.Alternate)
	{
		keys = new ushort[2]
		{
			Native.VirtualKey(k1),
			Native.VirtualKey(k2)
		};
		if (keys[0] == keys[1] && usage == HitKeyUsage.Alternate)
		{
			throw new ArgumentException("两个击打键不能相同。");
		}
		this.usage = usage.Validate();
		this.sink = sink;
		this.userHeld = userHeld;
	}

	public int UserHeldMask()
	{
		lock (gate)
		{
			int num = ((!owned[0] && userHeld(keys[0])) ? 1 : 0);
			if (keys[0] == keys[1])
			{
				return num;
			}
			return num | ((!owned[1] && userHeld(keys[1])) ? 2 : 0);
		}
	}

	public void Apply(KeyUpdate update, CancellationToken ct, Action<KeyDispatch> sent)
	{
		lock (gate)
		{
			if (stopped || ct.IsCancellationRequested)
			{
				return;
			}
			foreach (KeyDispatch change in update.Changes)
			{
				if (stopped || ct.IsCancellationRequested)
				{
					break;
				}
				int side = change.Side;
				if ((side < 0 || side > 1) ? true : false)
				{
					throw new ArgumentException("Invalid finger.");
				}
				int side2 = change.Side;
				int num = usage.ForcedSide();
				if (num >= 0 && side2 != num)
				{
					throw new IOException("击打键用法只允许一个键，已停止。");
				}
				if (change.Down)
				{
					if (owned[side2])
					{
						throw new IOException("击打键持有状态冲突，已停止。");
					}
					if (userHeld(keys[side2]))
					{
						throw new IOException("击打键刚被玩家占用，已停止以避免覆盖；仅按键时无需手动混按。");
					}
					sink.Key(keys[side2], down: true);
					owned[side2] = true;
					sent(change);
				}
				else if (owned[side2])
				{
					sink.Key(keys[side2], down: false);
					owned[side2] = false;
					sent(change);
				}
			}
		}
	}

	public void Release(Action<int>? released = null)
	{
		lock (gate)
		{
			List<Exception> list = new List<Exception>();
			for (int i = 0; i < 2; i++)
			{
				if (owned[i])
				{
					try
					{
						sink.Key(keys[i], down: false);
						owned[i] = false;
						this.Released?.Invoke(i);
						released?.Invoke(i);
					}
					catch (Exception item)
					{
						list.Add(item);
					}
				}
			}
			if (list.Count > 0)
			{
				throw new AggregateException("软件持键释放未确认，监护将继续处理。", list);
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
