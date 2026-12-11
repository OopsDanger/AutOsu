namespace Autosu.Core;

public sealed record ObjectEstimate(int ObjectIndex, int Value, bool AimConflict, int ComponentsHit, int ComponentsTotal, string Reason)
{
	public double? AccuracyPoints { get; set; }

	public double MaximumAccuracyPoints { get; set; } = 300.0;


	public bool? HeadHit { get; set; }

	public int TickMisses { get; set; }

	public int RepeatMisses { get; set; }

	public bool? TailHit { get; set; }

	public double? MeasuredTurns { get; set; }

	public double? RequiredTurns { get; set; }
}
