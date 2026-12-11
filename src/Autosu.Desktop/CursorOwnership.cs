using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class CursorOwnership
{
	[CompilerGenerated]
	private Func<Vec> _003Cread_003EP;

	private readonly Func<double> clock;

	private Vec? requested;

	private double sentAt;

	private double nextCheck;

	private double sum;

	private double maximum;

	private int samples;

	private int mismatches;

	private int consecutive;

	private int matches;

	private bool probePassed;

	public bool StartupProbePassed => probePassed;

	public CursorOwnershipSummary Summary => new CursorOwnershipSummary(samples, mismatches, consecutive, maximum, (samples == 0) ? 0.0 : (sum / (double)samples))
	{
		StartupProbePassed = StartupProbePassed
	};

	public CursorOwnership(Func<Vec> read, Func<double>? milliseconds = null)
	{
		_003Cread_003EP = read;
		clock = milliseconds ?? ((Func<double>)(() => (double)Stopwatch.GetTimestamp() * 1000.0 / (double)Stopwatch.Frequency));
	}

	public void BeforeMove()
	{
		double num = clock();
		Vec? vec = requested;
		if (!vec.HasValue)
		{
			return;
		}
		Vec valueOrDefault = vec.GetValueOrDefault();
		if (num < nextCheck)
		{
			return;
		}
		if (num - sentAt > 50.0)
		{
			consecutive = 0;
			matches = 0;
			requested = null;
			return;
		}
		Vec a = _003Cread_003EP();
		if (!a.IsFinite)
		{
			throw new IOException("无法读回系统光标，已停止输入。");
		}
		double num2 = Vec.Distance(a, valueOrDefault);
		samples++;
		sum += num2;
		maximum = Math.Max(maximum, num2);
		bool flag = num2 > 4.0;
		if (flag)
		{
			mismatches++;
		}
		consecutive = (flag ? (consecutive + 1) : 0);
		matches = ((!flag) ? (matches + 1) : 0);
		if (matches >= 3)
		{
			probePassed = true;
		}
		nextCheck = num + (double)(probePassed ? 50 : 2);
		if (consecutive < 3)
		{
			return;
		}
		throw new IOException("光标落点连续偏离，已停止输入。数位板用户请将笔移出板面，停止其他绝对定位来源后重试；lazer 请关闭内置平板处理器。");
	}

	public void Sent(Vec position)
	{
		double num = clock();
		Vec? vec = requested;
		if (!vec.HasValue)
		{
			nextCheck = num + (double)(probePassed ? 50 : 2);
		}
		requested = position;
		sentAt = num;
	}
}
