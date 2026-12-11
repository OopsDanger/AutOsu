namespace Autosu.Desktop;

internal sealed record ReleaseState(ReleaseTrust Trust, string Detail, string? Build, string? Sha256Prefix, string? Author = null);
