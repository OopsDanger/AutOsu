namespace Autosu.Core;

public sealed record PlannedKeyInterval(int ObjectIndex, ObjectKind Kind, double Start, double End, int Side);
