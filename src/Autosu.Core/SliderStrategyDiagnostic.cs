namespace Autosu.Core;

public sealed record SliderStrategyDiagnostic(int ObjectIndex, HumanSliderStrategy Strategy, string Reason, int ComponentsLost);
