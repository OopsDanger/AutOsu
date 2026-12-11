using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record LazerFrame(ClockObservation Clock, double WallMs, double SampleAge, double AdvanceAge, double Frequency, bool Connected);
