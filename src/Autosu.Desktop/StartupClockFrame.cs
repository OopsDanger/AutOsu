using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record StartupClockFrame(ClockObservation Clock, bool Connected, double AgeMs, double WallMs);
