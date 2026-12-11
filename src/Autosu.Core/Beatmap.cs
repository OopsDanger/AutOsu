using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Autosu.Core;

public sealed class Beatmap
{
	public GameClientKind Client { get; set; } = GameClientKind.Stable;


	public string FilePath { get; set; } = "";


	public string Hash { get; set; } = "";


	public string Artist { get; set; } = "";


	public string Title { get; set; } = "";


	public string Creator { get; set; } = "";


	public string Difficulty { get; set; } = "";


	public int FormatVersion { get; set; } = 14;


	public int Mode { get; set; }

	public double CS { get; set; } = 5.0;


	public double OD { get; set; } = 5.0;


	public double AR { get; set; } = 5.0;


	public double SliderMultiplier { get; set; } = 1.4;


	public double TickRate { get; set; } = 1.0;


	public double StackLeniency { get; set; } = 0.7;


	public List<HitObject> Objects { get; } = new List<HitObject>();


	public List<TimingPoint> Timing { get; } = new List<TimingPoint>();


	public List<BreakPeriod> Breaks { get; } = new List<BreakPeriod>();


	public string Display => string.Join(" — ", new string[2] { Artist, Title }.Where((string s) => !string.IsNullOrWhiteSpace(s))) + (string.IsNullOrWhiteSpace(Difficulty) ? "" : (" [" + Difficulty + "]"));

	public double Duration
	{
		get
		{
			if (Objects.Count != 0)
			{
				return Objects.Max((HitObject o) => o.End);
			}
			return 0.0;
		}
	}

	public double Radius => 54.4 - 4.48 * CS;

	public double PreemptMs
	{
		get
		{
			if (!(AR < 5.0))
			{
				return 1200.0 - 150.0 * (AR - 5.0);
			}
			return 1200.0 + 120.0 * (5.0 - AR);
		}
	}

	public static double Number(string s)
	{
		return double.Parse(s, CultureInfo.InvariantCulture);
	}
}
