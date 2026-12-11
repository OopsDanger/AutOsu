using System;

namespace Autosu.Core;

public sealed record SpinnerGesture(double DurationMs, SpinnerSample[] Samples, double AxisRatio = 1.0, double Rotation = 0.0, double CenterX = 0.0, double CenterY = 0.0)
{
	public Vec[] Trace { get; set; } = Array.Empty<Vec>();


	public string SourceReplay { get; set; } = "";


	public int SourceObjectIndex { get; set; } = -1;

}
