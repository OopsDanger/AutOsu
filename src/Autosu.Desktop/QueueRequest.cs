using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record QueueRequest(string FilePath, Mods Mods, double TargetAccuracy, string? ExpectedHash = null, AimMode Mode = AimMode.Human)
{
	public GameClientKind Client { get; set; } = GameClientKind.Stable;


	public double? OriginalStars { get; set; }

	public Guid Id { get; set; }

	public bool Completed { get; set; }

	public ControlMode Control { get; set; }

	public bool KeysOnlyTargetEnabled { get; set; }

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

}
