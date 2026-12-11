namespace Autosu.Core;

public sealed record PlannedHit(int ObjectIndex, double Time, int Side, int EstimatedValue, bool AimConflict);
