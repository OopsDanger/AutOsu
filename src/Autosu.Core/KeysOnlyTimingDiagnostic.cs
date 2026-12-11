namespace Autosu.Core;

public sealed record KeysOnlyTimingDiagnostic(int ObjectIndex, int RequestedValue, int TimingValue, string Reason);
