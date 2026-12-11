using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record OpeningCursorFrame(ClockObservation Clock, double WallMs, long UnixMs, double SampleAge, double StateAge, bool Connected);
