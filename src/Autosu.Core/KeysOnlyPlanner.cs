using System;
using System.Linq;

namespace Autosu.Core;

public static class KeysOnlyPlanner
{
	public static KeysOnlyPlan Build(Beatmap map, Mods mods, double? targetAccuracy = null, KeysOnlyJitter? jitter = null, HitKeyUsage keyUsage = HitKeyUsage.Alternate, KeysOnlyTailLift? tailLift = null, KeysOnlyHold? hold = null, bool manualSpinner = false, double fallbackMsReal = 0.0, double fallbackMaxMsReal = 0.0, int fallbackSeed = 0)
	{
		Beatmap map2 = map;
		ExecutionPolicy.Validate(ControlMode.KeysOnly, mods);
		jitter?.Validate();
		keyUsage.Validate();
		tailLift?.Validate();
		hold?.Validate();
		if (map2.Objects.Count == 0)
		{
			throw new ArgumentException("Empty beatmap.");
		}
		if (map2.Objects.Any((HitObject o) => !double.IsFinite(o.Start + o.End) || !o.Position.IsFinite || o.End < o.Start))
		{
			throw new ArgumentException("Invalid hit object.");
		}
		TapTarget[] targets = (from o in map2.Objects
			orderby o.Start, o.Index
			select new TapTarget(o, o.Start + ClientRules.Window(map2, 50))).ToArray();
		return new KeysOnlyPlan(map2, ModRules.Normalize(mods), targets)
		{
			Jitter = jitter,
			TailLift = tailLift,
			Hold = hold,
			ManualSpinner = manualSpinner,
			KeyUsage = keyUsage,
			FallbackMsReal = ((double.IsFinite(fallbackMsReal) && fallbackMsReal > 0.0) ? Math.Min(fallbackMsReal, 1000.0) : 0.0),
			FallbackMaxMsReal = ((double.IsFinite(fallbackMaxMsReal) && fallbackMaxMsReal > fallbackMsReal) ? Math.Min(fallbackMaxMsReal, 1000.0) : 0.0),
			FallbackSeed = fallbackSeed,
			Accuracy = ((!targetAccuracy.HasValue) ? null : KeysOnlyAccuracyController.Build(target: targetAccuracy.GetValueOrDefault(), map: map2, targets: targets))
		};
	}
}
