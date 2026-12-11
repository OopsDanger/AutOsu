using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class OpeningPolicy
{
	[CompilerGenerated]
	private OpeningOptions _003Coptions_003EP;

	public bool Attempted { get; private set; }

	public OpeningPolicy(OpeningOptions options)
	{
		_003Coptions_003EP = options;
	}

	public bool TrySkip(double song, double firstObject, double preempt, double rate, bool synchronized, bool hitSent, bool spaceHeld)
	{
		if (!_003Coptions_003EP.AutoSkipIntro || Attempted || !synchronized || hitSent || song >= firstObject - preempt || (firstObject - Math.Max(0.0, song)) / rate < 4000.0)
		{
			return false;
		}
		Attempted = true;
		return !spaceHeld;
	}
}
