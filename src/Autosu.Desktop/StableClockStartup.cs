using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class StableClockStartup
{
	internal static async Task Wait(string hash, Mods mods, int processId, long afterSequence, Func<StartupClockFrame> read, Action guard, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null)
	{
		ClockObservation first = null;
		ClockObservation previous = null;
		int progressing = 0;
		double? began = null;
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			guard();
			StartupClockFrame startupClockFrame = read();
			began.GetValueOrDefault();
			if (!began.HasValue)
			{
				double wallMs = startupClockFrame.WallMs;
				began = wallMs;
			}
			ClockObservation clock = startupClockFrame.Clock;
			GameSnapshot context = clock.Context;
			if (!startupClockFrame.Connected || !double.IsFinite(startupClockFrame.AgeMs) || startupClockFrame.AgeMs > 250.0)
			{
				throw new IOException("stable 开局歌曲时钟已过期；未发送游玩输入。");
			}
			if (context.Client != GameClientKind.Stable || context.ProcessId != processId || context.State != 2 || !context.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase) || ModRules.Normalize(context.Mods) != ModRules.Normalize(mods))
			{
				throw new IOException("stable 加载期间客户端、谱面或 Mod 已改变；未发送游玩输入。");
			}
			if (startupClockFrame.WallMs - began > 15000.0)
			{
				throw new TimeoutException("stable 开局歌曲时钟未开始推进；未发送游玩输入，请返回选歌后重试。");
			}
			if (clock.Sequence > afterSequence && clock.Sequence != previous?.Sequence)
			{
				bool flag = (object)previous == null || (previous.Epoch == clock.Epoch && previous.Source == clock.Source && clock.Raw >= previous.Raw - 20.0);
				if (context.Paused.GetValueOrDefault() || !flag)
				{
					first = null;
					progressing = 0;
				}
				else
				{
					if ((object)first == null)
					{
						first = clock;
					}
					progressing++;
					if (progressing >= 3 && clock.Raw > first.Raw && (double)(clock.Received - first.Received) * 1000.0 / (double)Stopwatch.Frequency >= 32.0)
					{
						break;
					}
				}
				previous = clock;
			}
			await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(8, ct);
		}
	}
}
