using System.Collections.Generic;

namespace Autosu.Core;

public sealed record KeysOnlyJitterSummary(double MaximumMsReal, int Seed, int Draws, int Presses, int Skipped, int Pending, IReadOnlyList<KeysOnlyJitterDecision> Decisions, bool DecisionsTruncated)
{
	public KeysOnlyJitterDirection Direction { get; set; }

	public KeysOnlyJitterShape Shape { get; set; }

	public double PeakMsReal { get; set; }
}
