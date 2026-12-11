namespace Autosu.Desktop;

internal sealed record LazerIndexResponse(int Schema, string Status, LazerIndexRow[] Maps, int Skipped = 0, bool Truncated = false);
