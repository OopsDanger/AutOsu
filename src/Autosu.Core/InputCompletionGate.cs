using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class InputCompletionGate
{
	[CompilerGenerated]
	private double _003CfinalIntervalEnd_003EP;

	[CompilerGenerated]
	private double _003CtimeoutMs_003EP;

	private double? lastWall;

	private double waiting;

	public bool Complete { get; private set; }

	public InputCompletionGate(double finalIntervalEnd, double timeoutMs = 15000.0)
	{
		_003CfinalIntervalEnd_003EP = finalIntervalEnd;
		_003CtimeoutMs_003EP = timeoutMs;
	}

	public bool Observe(double song, double wall, bool paused)
	{
		if (!double.IsFinite(song) || !double.IsFinite(wall) || !double.IsFinite(_003CfinalIntervalEnd_003EP) || _003CtimeoutMs_003EP <= 0.0)
		{
			throw new ArgumentException("Invalid completion observation.");
		}
		if (!Complete && !paused && song >= _003CfinalIntervalEnd_003EP)
		{
			Complete = true;
			lastWall = wall;
		}
		if (Complete)
		{
			double? num = lastWall;
			if (num.HasValue)
			{
				double valueOrDefault = num.GetValueOrDefault();
				if (wall < valueOrDefault)
				{
					throw new ArgumentException("Wall clock rewound.");
				}
				if (!paused)
				{
					waiting += wall - valueOrDefault;
				}
			}
			lastWall = wall;
			if (waiting > _003CtimeoutMs_003EP)
			{
				throw new TimeoutException("Input completed but no current result was observed.");
			}
		}
		return Complete;
	}
}
