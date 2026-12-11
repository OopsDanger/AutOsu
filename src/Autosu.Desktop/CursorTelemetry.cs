using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record CursorTelemetry(double WallMs, double Song, Vec Sent, Vec? Actual);
