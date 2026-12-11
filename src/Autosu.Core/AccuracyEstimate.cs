using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public sealed record AccuracyEstimate(IReadOnlyList<ObjectEstimate> Objects, string[] Uncertainties)
{
	public double MaximumPoints => Objects.Sum((ObjectEstimate o) => o.MaximumAccuracyPoints);

	public double Points => Objects.Sum((ObjectEstimate o) => o.AccuracyPoints ?? ((double)o.Value));

	public double Accuracy
	{
		get
		{
			if (MaximumPoints != 0.0)
			{
				return 100.0 * Points / MaximumPoints;
			}
			return 0.0;
		}
	}

	public int N300 => Objects.Count((ObjectEstimate o) => o.Value == 300);

	public int N100 => Objects.Count((ObjectEstimate o) => o.Value == 100);

	public int N50 => Objects.Count((ObjectEstimate o) => o.Value == 50);

	public int Misses => Objects.Count((ObjectEstimate o) => o.Value == 0);

	public string Confidence => "approximate, not client verified";
}
