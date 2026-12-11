using System;
using System.Runtime.CompilerServices;

namespace Autosu.Desktop;

internal sealed class OwnedKeyPulse : IDisposable
{
	[CompilerGenerated]
	private IKeyboardSink _003Csink_003EP;

	[CompilerGenerated]
	private ushort _003Ckey_003EP;

	private readonly object gate;

	private bool held;

	private bool disposed;

	private double releaseAt;

	public OwnedKeyPulse(IKeyboardSink sink, ushort key)
	{
		_003Csink_003EP = sink;
		_003Ckey_003EP = key;
		gate = new object();
	}

	public bool Start(double now, bool userHeld)
	{
		lock (gate)
		{
			if (disposed || held || userHeld)
			{
				return false;
			}
			_003Csink_003EP.Key(_003Ckey_003EP, down: true);
			held = true;
			releaseAt = now + 35.0;
			return true;
		}
	}

	public void Tick(double now)
	{
		lock (gate)
		{
			if (held && now >= releaseAt)
			{
				Release();
			}
		}
	}

	public void Release()
	{
		lock (gate)
		{
			if (held)
			{
				_003Csink_003EP.Key(_003Ckey_003EP, down: false);
				held = false;
			}
		}
	}

	public void Dispose()
	{
		lock (gate)
		{
			disposed = true;
			Release();
		}
	}
}
