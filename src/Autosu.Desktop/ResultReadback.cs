using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class ResultReadback
{
	internal static GameSnapshot Latest(GameSnapshot websocket, GameSnapshot clock)
	{
		if (clock.Received <= websocket.Received)
		{
			return websocket;
		}
		return clock;
	}

	internal static async Task<GameSnapshot?> Collect(Beatmap map, Mods mods, int? processId, Func<GameSnapshot> read, Func<bool> connected, Action guard, Action<GameSnapshot> validateSession, Action<string> report, CancellationToken ct, Func<int, CancellationToken, Task>? delay = null, Func<double>? elapsed = null)
	{
		Action<string> report2 = report;
		Stopwatch watch = Stopwatch.StartNew();
		if (elapsed == null)
		{
			elapsed = () => watch.Elapsed.TotalMilliseconds;
		}
		GameSnapshot previous = null;
		bool sawResults = false;
		string lastStage = null;
		while (elapsed() < 5000.0)
		{
			ct.ThrowIfCancellationRequested();
			guard();
			GameSnapshot gameSnapshot = read();
			if (!connected() || gameSnapshot.Received <= 0 || Stopwatch.GetElapsedTime(gameSnapshot.Received).TotalMilliseconds > 1000.0)
			{
				throw new IOException("成绩读取时状态服务断开或数据过期，队列已停止。");
			}
			QueueRunner.RequireResultClient(map, gameSnapshot, processId);
			if (!gameSnapshot.Hash.Equals(map.Hash, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("成绩读取时谱面身份改变，未读取旧成绩。");
			}
			int state = gameSnapshot.State;
			if ((state == 0 || state == 2) ? true : false)
			{
				if (!gameSnapshot.Paused.GetValueOrDefault() && (!gameSnapshot.Failed || mods.HasFlag(Mods.NF)))
				{
					if (gameSnapshot.State == 2)
					{
						double? liveTime = gameSnapshot.LiveTime;
						if (liveTime.HasValue)
						{
							double valueOrDefault = liveTime.GetValueOrDefault();
							if (valueOrDefault < map.Duration - 250.0)
							{
								goto IL_01a9;
							}
						}
					}
					if (!SameLiveMods(gameSnapshot.Mods, mods))
					{
						throw new IOException("成绩读取时 Mods 改变，未读取旧成绩。");
					}
					previous = null;
					Waiting("waiting-result-state");
					await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(50, ct);
					continue;
				}
				goto IL_01a9;
			}
			if (gameSnapshot.State != 7)
			{
				throw new IOException("成绩读取时离开本局成绩流程，本项保留未完成。");
			}
			validateSession(gameSnapshot);
			sawResults = true;
			if (gameSnapshot.Client == GameClientKind.Lazer && gameSnapshot.Mods == Mods.None && mods != 0 && elapsed() < 3000.0)
			{
				previous = null;
				Waiting("waiting-result-mods");
				await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(50, ct);
				continue;
			}
			if (!ResultIdentity.Matches(gameSnapshot, map.Hash, mods))
			{
				throw new IOException("成绩页 Mods 不匹配，未读取旧成绩。");
			}
			int num;
			if (gameSnapshot.N300 >= 0 && gameSnapshot.N100 >= 0 && gameSnapshot.N50 >= 0 && gameSnapshot.Misses >= 0)
			{
				double accuracy = gameSnapshot.Accuracy;
				if (accuracy >= 0.0 && accuracy <= 100.0 && (long)gameSnapshot.N300 + (long)gameSnapshot.N100 + gameSnapshot.N50 + gameSnapshot.Misses == map.Objects.Count)
				{
					if (gameSnapshot.Client == GameClientKind.Lazer)
					{
						if (gameSnapshot.JudgementsAvailable)
						{
							LazerTelemetry? lazer = gameSnapshot.Lazer;
							num = (((object)lazer != null && (lazer.Components?.Available).GetValueOrDefault()) ? 1 : 0);
						}
						else
						{
							num = 0;
						}
					}
					else
					{
						num = 1;
					}
					goto IL_047d;
				}
			}
			num = 0;
			goto IL_047d;
			IL_01a9:
			throw new IOException("成绩读取时检测到重试、暂停或失败，本项保留未完成。");
			IL_047d:
			bool flag = (byte)num != 0;
			if (flag && (object)previous != null && gameSnapshot.Received > previous.Received)
			{
				int n = gameSnapshot.N300;
				state = gameSnapshot.N100;
				int n2 = gameSnapshot.N50;
				int misses = gameSnapshot.Misses;
				double accuracy = gameSnapshot.Accuracy;
				LazerComponents lazerComponents = gameSnapshot.Lazer?.Components;
				int n3 = previous.N300;
				int n4 = previous.N100;
				int n5 = previous.N50;
				int misses2 = previous.Misses;
				double accuracy2 = previous.Accuracy;
				LazerComponents lazerComponents2 = previous.Lazer?.Components;
				if (n == n3 && state == n4 && n2 == n5 && misses == misses2 && accuracy == accuracy2 && lazerComponents == lazerComponents2)
				{
					return gameSnapshot;
				}
			}
			previous = (flag ? gameSnapshot : null);
			Waiting(flag ? "waiting-stable-judgements" : "waiting-complete-judgements");
			await (delay ?? new Func<int, CancellationToken, Task>(Task.Delay))(100, ct);
		}
		if (!sawResults)
		{
			throw new IOException("已停止输入，但成绩页状态未在 5 秒内同步；本项保留未完成，请反馈日志。");
		}
		ct.ThrowIfCancellationRequested();
		guard();
		GameSnapshot gameSnapshot2 = read();
		if (!connected() || gameSnapshot2.State != 7 || Stopwatch.GetElapsedTime(gameSnapshot2.Received).TotalMilliseconds > 1000.0)
		{
			throw new IOException("成绩读取结束时状态仍未同步，队列已停止。");
		}
		QueueRunner.RequireResultClient(map, gameSnapshot2, processId);
		validateSession(gameSnapshot2);
		if (!ResultIdentity.Matches(gameSnapshot2, map.Hash, mods))
		{
			throw new IOException("成绩读取结束时本局身份不匹配，未读取旧成绩。");
		}
		return null;
		void Waiting(string stage)
		{
			if (lastStage != stage)
			{
				lastStage = stage;
				report2(stage);
			}
		}
	}

	private static bool SameLiveMods(Mods observed, Mods requested)
	{
		try
		{
			return ModRules.Normalize(observed) == ModRules.Normalize(requested);
		}
		catch (ArgumentException)
		{
			return false;
		}
	}
}
