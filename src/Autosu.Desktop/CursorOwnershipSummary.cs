namespace Autosu.Desktop;

internal sealed record CursorOwnershipSummary(int Samples, int Mismatches, int Consecutive, double MaximumResidualPixels, double MeanResidualPixels)
{
	public bool StartupProbePassed { get; set; }
}
