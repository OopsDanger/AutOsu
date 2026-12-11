namespace Autosu.Core;

public sealed record MotionLimit(int ObjectIndex, string Component, double Time, double Distance, string Reason);
