namespace Autosu.Core;

internal sealed record SharedStyleData(int Version, int Direction, double Curvature, double AimOffsetFraction, double DwellMs, double Alternation, double TapHoldMs, double TimingBiasMs, double TimingSdMs, double[][] Contours, double[][] Tempo);
