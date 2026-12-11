namespace Autosu.Desktop;

internal sealed class LayoutStability
{
	private Playfield? prior;

	private double stableAt;

	public bool Observe(Playfield field, double elapsedMs)
	{
		if ((object)prior == null || !prior.SameLayout(field))
		{
			prior = field;
			stableAt = elapsedMs;
			return false;
		}
		return elapsedMs - stableAt >= 250.0;
	}

	public void Reset()
	{
		prior = null;
	}
}
