using System.Collections.Generic;

namespace Autosu.Core;

public sealed record KeysOnlyAccuracySummary(double Target, double TimingReference, KeysOnlyJudgements? ObservedJudgements, int SafetyFallbacks, int FeedbackUnavailableSamples, IReadOnlyList<string> Limits, IReadOnlyList<KeysOnlyTimingDiagnostic> Decisions, bool DecisionsTruncated)
{
	public bool FeedbackResetDetected { get; set; }
}
