namespace Autosu.Core;

public sealed record KeysOnlyJitterDecision(int ObjectIndex, string Kind, double SampleMsReal, double ReadySongTime, double DueSongTime, double? SentSongTime, double? ObservedWaitMsReal, string Outcome);
