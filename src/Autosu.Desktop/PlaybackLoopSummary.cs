using System.Collections.Generic;

namespace Autosu.Desktop;

internal sealed record PlaybackLoopSummary(long Iterations, double MaximumIterationMs, double MaximumStageMs, IReadOnlyList<PlaybackLoopDelay> RecentDelays, int Gen0Collections, int Gen1Collections, int Gen2Collections);
