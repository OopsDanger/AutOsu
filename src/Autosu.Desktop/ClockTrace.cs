using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record ClockTrace(double WallMs, ClockObservation Observation, string Phase, string Reason);
