namespace Autosu.Core;

public sealed record KeyDispatch(int ObjectIndex, int Side, bool Down, double PlannedTime, string Reason = "scheduled");
