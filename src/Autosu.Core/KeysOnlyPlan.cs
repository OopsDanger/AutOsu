using System;
using System.Collections.Generic;

namespace Autosu.Core;

public sealed record KeysOnlyPlan(Beatmap Map, Mods Mods, IReadOnlyList<TapTarget> Targets)
{
	public KeysOnlyAccuracyPlan? Accuracy { get; set; }

	public KeysOnlyJitter? Jitter { get; set; }

	public KeysOnlyTailLift? TailLift { get; set; }

	public KeysOnlyHold? Hold { get; set; }

	public bool ManualSpinner { get; set; }

	public double TailMarginRealMs => Math.Max(Math.Max(Jitter?.EarlyLimit ?? 0.0, Jitter?.LateLimit ?? 0.0), TailLift?.LateLimit ?? 0.0) + (Hold?.MaximumMsReal ?? TapHoldMsReal) + 20.0;

	public HitKeyUsage KeyUsage { get; set; }

	public double TapHoldMsReal => 20.0;

	/// <summary>Earliest moment the late fallback may fire (0 = off).</summary>
	public double FallbackMsReal { get; set; }

	/// <summary>Latest moment the late fallback may fire; below the lower bound means "same as lower".</summary>
	public double FallbackMaxMsReal { get; set; }

	/// <summary>Seed for the per-note fallback draw, so a run stays reproducible.</summary>
	public int FallbackSeed { get; set; }

	public double ReleaseGapMsReal => 5.0;
}
