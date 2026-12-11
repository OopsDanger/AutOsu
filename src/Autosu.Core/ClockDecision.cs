namespace Autosu.Core;

public sealed record ClockDecision(PlaybackPhase Phase, bool Rejoin, string Reason);
