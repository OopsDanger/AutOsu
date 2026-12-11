using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Autosu.Desktop;

internal sealed class PlaybackContextGuard
{
	[CompilerGenerated]
	private Action _003Clayout_003EP;

	[CompilerGenerated]
	private Action _003Cime_003EP;

	[CompilerGenerated]
	private Action<string> _003Cstage_003EP;

	private readonly Func<double> clock;

	private double next;

	public PlaybackContextGuard(Action layout, Action ime, Action<string> stage, Func<double>? milliseconds = null)
	{
		_003Clayout_003EP = layout;
		_003Cime_003EP = ime;
		_003Cstage_003EP = stage;
		clock = milliseconds ?? ((Func<double>)(() => (double)Stopwatch.GetTimestamp() * 1000.0 / (double)Stopwatch.Frequency));
		next = double.NegativeInfinity;
	}

	internal void Require(bool pressing = false)
	{
		double num = clock();
		if (pressing || !(num < next))
		{
			_003Cstage_003EP("keyboard layout read");
			_003Clayout_003EP();
			_003Cstage_003EP("IME read");
			_003Cime_003EP();
			next = clock() + 50.0;
			_003Cstage_003EP("input context confirmed");
		}
	}
}
