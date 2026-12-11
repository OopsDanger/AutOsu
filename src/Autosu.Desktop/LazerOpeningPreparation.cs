using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class LazerOpeningPreparation
{
	internal static async Task<OpeningCursorResult> Run(Beatmap map, Mods mods, HumanProfile? profile, double visibleAt, long afterSequence, Func<OpeningCursorFrame> read, Action guard, Func<Vec> actualCursor, Func<Vec, Vec> toScreen, MouseSession mouse, Action<Vec> moved, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null)
	{
		OpeningApproach path = null;
		double begin = 0.0;
		double last = 0.0;
		double distance = 0.0;
		HitObject first = map.Objects[0];
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			guard();
			OpeningCursorFrame openingCursorFrame = read();
			ClockObservation clock = openingCursorFrame.Clock;
			GameSnapshot context = clock.Context;
			if (!openingCursorFrame.Connected || openingCursorFrame.SampleAge > 250.0 || openingCursorFrame.StateAge > 1000.0 || !double.IsFinite(openingCursorFrame.WallMs))
			{
				throw new IOException("lazer 开局准备数据过期，未继续移动。");
			}
			LazerReadiness.RequireSameIdentity(context, map.Hash, "2026.1117.0", mods);
			if (context.State == 2 && clock.Sequence > afterSequence)
			{
				LazerTelemetry? lazer = context.Lazer;
				if ((object)lazer != null && lazer.PlayerActive.GetValueOrDefault())
				{
					if (first.Kind == ObjectKind.Spinner || clock.Raw < visibleAt)
					{
						return new OpeningCursorResult(Used: false, Completed: false, 0.0, 0.0, clock.Raw, "first head not yet visible or spinner opening");
					}
					if (clock.Raw >= 0.0)
					{
						return new OpeningCursorResult(path != null, Completed: false, path?.DurationMs ?? 0.0, distance, clock.Raw, "song already advancing; join from actual cursor");
					}
					LazerPauseStatus pauseStatus = context.Lazer.PauseStatus;
					if ((object)pauseStatus == null || !pauseStatus.Fresh(openingCursorFrame.UnixMs))
					{
						throw new IOException("lazer 加载阶段的暂停状态未确认，请使用自带状态服务后重试；未移动或击打。");
					}
					if (pauseStatus.Visible != false || pauseStatus.Pending != false)
					{
						throw new IOException("检测到手动暂停或等待恢复，已停止开局移动。");
					}
					if (path == null)
					{
						Vec vec = actualCursor();
						path = new OpeningApproach(vec, first.Position, profile);
						distance = Vec.Distance(vec, first.Position);
						double wallMs;
						last = (wallMs = openingCursorFrame.WallMs);
						begin = wallMs;
					}
					if (openingCursorFrame.WallMs - last > 50.0)
					{
						throw new IOException("开局移动线程停顿超过 50ms，已停止以避免跳跃补点。");
					}
					last = openingCursorFrame.WallMs;
					Vec vec2 = toScreen(path.At(openingCursorFrame.WallMs - begin));
					if (!mouse.Move(vec2, ct))
					{
						throw new OperationCanceledException("Opening cursor session stopped", ct);
					}
					moved(vec2);
					if (openingCursorFrame.WallMs - begin >= path.DurationMs)
					{
						return new OpeningCursorResult(Used: true, Completed: true, path.DurationMs, distance, clock.Raw, "visible first head reached during verified loading; zero hit keys");
					}
					if (openingCursorFrame.WallMs - begin > 8000.0)
					{
						break;
					}
					await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(2, ct);
					continue;
				}
			}
			throw new IOException("lazer 开局场景身份未确认，未继续移动。");
		}
		throw new IOException("开局移动未在容量限制内完成，已停止。");
	}
}
