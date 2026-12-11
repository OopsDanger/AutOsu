using System;
using System.Collections.Generic;

namespace Autosu.Core;

public sealed record AimOnlyPlan(Beatmap Map, Mods Mods, HumanProfile Profile, AbilityAdaptation Adaptation, IReadOnlyList<AimFrame> Frames, IReadOnlyList<double> PerceivedTimes, IReadOnlyList<double> MovementStarts, IReadOnlyList<MotionLimit> Limits)
{
	public MotionPeaks PlannedPeaks { get; set; } = new MotionPeaks(0.0, 0.0, 0.0);


	public Vec At(double time)
	{
		int num = 0;
		int num2 = Frames.Count - 1;
		while (num < num2)
		{
			int num3 = (num + num2 + 1) / 2;
			if (Frames[num3].Time <= time)
			{
				num = num3;
			}
			else
			{
				num2 = num3 - 1;
			}
		}
		AimFrame aimFrame = Frames[num];
		if (num + 1 >= Frames.Count)
		{
			return aimFrame.Position;
		}
		AimFrame aimFrame2 = Frames[num + 1];
		return Vec.Lerp(aimFrame.Position, aimFrame2.Position, Math.Clamp((time - aimFrame.Time) / (aimFrame2.Time - aimFrame.Time), 0.0, 1.0));
	}
}
