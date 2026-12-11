namespace Autosu.Core;

public sealed record ClockObservation(long Sequence, long Epoch, double Raw, double Estimated, long Received, long Advanced, GameSnapshot Context, string Source, string ResetReason);
