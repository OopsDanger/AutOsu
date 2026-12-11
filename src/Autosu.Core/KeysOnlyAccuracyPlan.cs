using System.Collections.Generic;

namespace Autosu.Core;

public sealed record KeysOnlyAccuracyPlan(double Target, double TimingReference, IReadOnlyList<KeysOnlyTiming> Initial, IReadOnlyList<string> Limits);
