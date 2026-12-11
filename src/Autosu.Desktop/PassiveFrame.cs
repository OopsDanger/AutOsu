using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record PassiveFrame(ClockObservation Clock, double WallMs, double SampleAge, double AdvanceAge, double Frequency, bool Connected, double StateAge, bool ExitKey = false, bool RetryKey = false);
