using System;
using System.Linq;

namespace Autosu.Core;

public sealed record LibraryEntry(Beatmap Map, LibraryMetadata Metadata)
{
	public string Display => Map.Display;

	public string StarDisplay
	{
		get
		{
			double? originalStars = Metadata.OriginalStars;
			if (originalStars.HasValue)
			{
				double valueOrDefault = originalStars.GetValueOrDefault();
				return $"{valueOrDefault:F2}★";
			}
			return "未知";
		}
	}

	public double DurationSeconds => Math.Max(0.0, Map.Duration - Map.Objects.Min((HitObject o) => o.Start)) / 1000.0;

	public string LengthDisplay => TimeSpan.FromSeconds(DurationSeconds).ToString("m\\:ss");

	public static LibraryEntry Create(Beatmap map, StarDatabase? db, DateTimeOffset firstSeen)
	{
		double[] array = (from t in map.Timing
			where t.Uninherited && t.BeatLength > 0.0
			select 60000.0 / t.BeatLength).Where(double.IsFinite).ToArray();
		double value;
		double? originalStars = (((object)db != null && db.Stars.TryGetValue(map.Hash, out value)) ? new double?(value) : null);
		return new LibraryEntry(map, new LibraryMetadata(map.Hash, originalStars, originalStars.HasValue ? "osu!.db:no-mod:standard:md5" : "unknown", db?.Version, (array.Length != 0) ? new double?(array.Min()) : null, (array.Length != 0) ? new double?(array.Max()) : null, firstSeen));
	}
}
