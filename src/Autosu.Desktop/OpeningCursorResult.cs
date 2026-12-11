namespace Autosu.Desktop;

internal sealed record OpeningCursorResult(bool Used, bool Completed, double DurationMs, double Distance, double Raw, string Reason);
