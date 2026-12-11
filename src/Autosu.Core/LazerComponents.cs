namespace Autosu.Core;

public sealed record LazerComponents(int? SliderEnds, int? SmallTicks, int? LargeTicks)
{
	public int? LargeTickMisses { get; set; }

	public int? SmallTickMisses { get; set; }

	public int? MaximumSliderEnds { get; set; }

	public int? MaximumLargeTicks { get; set; }

	public int? MaximumSmallTicks { get; set; }

	public bool Available
	{
		get
		{
			if (SliderEnds >= 0 && SmallTicks >= 0)
			{
				return LargeTicks >= 0;
			}
			return false;
		}
	}

	public bool MaximumAvailable
	{
		get
		{
			if (MaximumSliderEnds >= 0 && MaximumLargeTicks >= 0)
			{
				return MaximumSmallTicks >= 0;
			}
			return false;
		}
	}

	public bool AllCollected
	{
		get
		{
			if (Available && MaximumAvailable && LargeTickMisses == 0 && SmallTickMisses == 0 && SliderEnds == MaximumSliderEnds && LargeTicks == MaximumLargeTicks)
			{
				return SmallTicks == MaximumSmallTicks;
			}
			return false;
		}
	}
}
