using System;
using System.Threading;

namespace Autosu.Core;

public static class Planner
{
	public static PlayPlan Build(Beatmap map, Mods mods, HumanProfile profile, double target, AimMode mode, CancellationToken cancellation = default(CancellationToken), double? originalStars = null, HitKeyUsage keyUsage = HitKeyUsage.Alternate)
	{
		if (!ExecutionPolicy.SoftwareInput(mods))
		{
			throw new ArgumentException("练习／观看不生成软件轨迹或准确度估计。");
		}
		return mode switch
		{
			AimMode.Human => AdaptiveHumanPlanner.Build(map, mods, target, cancellation, originalStars, keyUsage), 
			AimMode.Mechanical => MechanicalPlanner.Build(map, mods, profile, cancellation, keyUsage), 
			_ => throw new ArgumentException("Invalid aim mode."), 
		};
	}
}
