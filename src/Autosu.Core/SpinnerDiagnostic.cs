namespace Autosu.Core;

public sealed record SpinnerDiagnostic(int ObjectIndex, int GestureIndex, string SourceSample, int[] ContourGestureIndices, bool UsesHandContours, double SpeedScale, double ReferenceTurnsPerSecond, double PlannedTurnsPerSecond, MotionPeaks RequestedPeaks, MotionPeaks SelectedPeaks, string[] LimitReasons)
{
	public MotionPeaks? ExecutedPeaks { get; set; }

	public double ExecutedTurnsPerSecond { get; set; }

	public bool EntryExitWithinLimits { get; set; }
}
