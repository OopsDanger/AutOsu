using System;
using System.Linq;

namespace Autosu.Core;

public sealed record LibraryFilter
{
	public string Search { get; set; } = "";


	public NumericRange Stars { get; set; } = new NumericRange();


	public NumericRange Duration { get; set; } = new NumericRange();


	public NumericRange Bpm { get; set; } = new NumericRange();


	public NumericRange AR { get; set; } = new NumericRange();


	public NumericRange OD { get; set; } = new NumericRange();


	public NumericRange CS { get; set; } = new NumericRange();


	public bool IncludeUnknown { get; set; }

	public string Sort { get; set; } = "Title";


	public bool Valid => new NumericRange[6] { Stars, Duration, Bpm, AR, OD, CS }.All((NumericRange r) => r.Valid);

	public bool Matches(LibraryEntry entry)
	{
		if (Valid && (entry.Display + " " + entry.Map.Creator).Contains(Search, StringComparison.OrdinalIgnoreCase) && Stars.Matches(entry.Metadata.OriginalStars, entry.Metadata.OriginalStars, IncludeUnknown) && Duration.Matches(entry.DurationSeconds, entry.DurationSeconds, IncludeUnknown) && Bpm.Matches(entry.Metadata.BpmMin, entry.Metadata.BpmMax, IncludeUnknown) && AR.Matches(entry.Map.AR, entry.Map.AR, IncludeUnknown) && OD.Matches(entry.Map.OD, entry.Map.OD, IncludeUnknown))
		{
			return CS.Matches(entry.Map.CS, entry.Map.CS, IncludeUnknown);
		}
		return false;
	}
}
