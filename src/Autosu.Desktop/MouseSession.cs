using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class MouseSession : IDisposable
{
	[CompilerGenerated]
	private IMouseSink _003Csink_003EP;

	private readonly object gate;

	private bool stopped;

	public CursorOwnership? Ownership { get; }

	public MouseSession(IMouseSink sink)
	{
		_003Csink_003EP = sink;
		gate = new object();
		Ownership = ((_003Csink_003EP is ICursorReadback cursorReadback) ? new CursorOwnership(cursorReadback.ReadCursor) : null);
	}

	public bool Move(Vec screen, CancellationToken ct)
	{
		lock (gate)
		{
			if (stopped || ct.IsCancellationRequested)
			{
				return false;
			}
			if (!screen.IsFinite)
			{
				throw new IOException("光标轨迹无效，已停止移动。");
			}
			Ownership?.BeforeMove();
			_003Csink_003EP.Move(screen);
			Ownership?.Sent(screen);
			return true;
		}
	}

	public void Stop()
	{
		lock (gate)
		{
			stopped = true;
		}
	}

	public void Dispose()
	{
		Stop();
	}
}
