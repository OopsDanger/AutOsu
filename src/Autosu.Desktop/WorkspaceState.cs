using System.Text.Json.Serialization;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record WorkspaceState(string Target, string Mods, QueueRequest[] Queue, string? SelectedMap, int SelectedQueue)
{
	public int SchemaVersion { get; set; } = 17;


	public bool KeysOnlyTargetEnabled { get; set; }

	[JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
	public double KeysOnlyDelayMsReal { get; set; } = 10.0;


	public KeysOnlyJitterDirection KeysOnlyJitterDirection { get; set; }

	public KeysOnlyJitterShape KeysOnlyJitterShape { get; set; }

	public double KeysOnlyJitterPeakMsReal { get; set; }

	public double KeysOnlyTailLiftMsReal { get; set; }

	public double KeysOnlyTailLateMsReal { get; set; }

	public double KeysOnlyEarlyMsReal { get; set; }

	public double KeysOnlyFallbackMsReal { get; set; }

	public double KeysOnlyFallbackMaxMsReal { get; set; }

	public double KeysOnlyHoldMsReal { get; set; } = 20.0;


	public double KeysOnlyHoldPeakMsReal { get; set; } = 20.0;


	public bool KeysOnlyManualSpinner { get; set; }

	public HitKeyUsage HitKeyUsage { get; set; }

	public bool CustomHitKeys { get; set; }

	public string HitKeyFirst { get; set; } = "";


	public string HitKeySecond { get; set; } = "";


	public ControlMode Control { get; set; }

	public OpeningOptions Opening { get; set; } = new OpeningOptions();


	public AimMode DefaultMode { get; set; }

	public AccuracyPolicy? AccuracyPolicy { get; set; }

	public LibraryFilter? Filter { get; set; }

	public ModSelection? ModOptions { get; set; }

	public string[]? QueueModTexts { get; set; }
}
