using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Autosu.Desktop;

internal sealed class PlaybackLoopBudget
{
	private readonly Func<double> clock;

	private readonly int gen0 = GC.CollectionCount(0);

	private readonly int gen1 = GC.CollectionCount(1);

	private readonly int gen2 = GC.CollectionCount(2);

	private readonly Queue<PlaybackLoopDelay> delays = new Queue<PlaybackLoopDelay>(32);

	private string stage = "initializing";

	private double? stageAt;

	private double? iterationAt;

	private double? frameAt;

	private double maximumIteration;

	private double maximumStage;

	private long iterations;

	public PlaybackLoopSummary Summary => new PlaybackLoopSummary(iterations, maximumIteration, maximumStage, delays.ToArray(), GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2);

	public PlaybackLoopBudget(Func<double>? milliseconds = null)
	{
		clock = milliseconds ?? (() => (double)Stopwatch.GetTimestamp() * 1000.0 / (double)Stopwatch.Frequency);
	}

	public void BeginIteration()
	{
		double num = clock();
		double? num2 = iterationAt;
		if (num2.HasValue)
		{
			double valueOrDefault = num2.GetValueOrDefault();
			maximumIteration = Math.Max(maximumIteration, num - valueOrDefault);
		}
		iterationAt = num;
		frameAt = null;
		iterations++;
		At("loop guards");
	}

	public void At(string next)
	{
		double num = clock();
		double? num2 = stageAt;
		if (num2.HasValue)
		{
			double valueOrDefault = num2.GetValueOrDefault();
			double num3 = num - valueOrDefault;
			maximumStage = Math.Max(maximumStage, num3);
			if (num3 > 8.0)
			{
				Retain(stage, num3);
			}
		}
		stageAt = num;
		stage = next;
	}

	public void ObserveFrame()
	{
		frameAt = clock();
		At("clock lifecycle");
	}

	private void Retain(string name, double elapsed)
	{
		if (double.IsFinite(elapsed) && !(elapsed < 0.0))
		{
			if (delays.Count == 32)
			{
				delays.Dequeue();
			}
			delays.Enqueue(new PlaybackLoopDelay(name, elapsed));
		}
	}

	public void RequireFreshInput()
	{
		double? num = frameAt;
		double num2;
		if (num.HasValue)
		{
			double valueOrDefault = num.GetValueOrDefault();
			num2 = clock() - valueOrDefault;
		}
		else
		{
			num2 = double.PositiveInfinity;
		}
		double num3 = num2;
		if (!double.IsFinite(num3) || num3 < 0.0 || num3 > 50.0)
		{
			throw Stall("dispatch frame age", num3);
		}
	}

	public IOException Stall(string reason, double elapsed)
	{
		string value = ((double.IsFinite(elapsed) && elapsed >= 0.0) ? $"{elapsed:F3}ms" : "unavailable");
		IOException result = new IOException($"输入线程停顿超过 50ms，已停止以避免跳跃补点。{reason}={value}; stage={stage}");
		try
		{
			double num = clock();
			double num3;
			double? num2;
			if (!double.IsFinite(elapsed) || !(elapsed >= 0.0))
			{
				num2 = stageAt;
				if (num2.HasValue)
				{
					double valueOrDefault = num2.GetValueOrDefault();
					num3 = num - valueOrDefault;
				}
				else
				{
					num3 = 0.0;
				}
			}
			else
			{
				num3 = elapsed;
			}
			double num4 = num3;
			if (double.IsFinite(num4) && num4 >= 0.0)
			{
				maximumStage = Math.Max(maximumStage, num4);
				Retain(stage, num4);
			}
			num2 = iterationAt;
			if (num2.HasValue)
			{
				double valueOrDefault2 = num2.GetValueOrDefault();
				if (double.IsFinite(num - valueOrDefault2))
				{
					maximumIteration = Math.Max(maximumIteration, Math.Max(0.0, num - valueOrDefault2));
				}
			}
			stageAt = num;
		}
		catch
		{
		}
		return result;
	}
}
