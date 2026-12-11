using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public sealed record PlayPlan(Beatmap Map, Mods Mods, HumanProfile Profile, double TargetAccuracy, double EstimatedAccuracy, double NearestDiscreteAccuracy, int AbilityConflicts, int SimplifiedSliders, IReadOnlyList<PlannedFrame> Frames, IReadOnlyList<PlannedHit> Hits)
{
	public IReadOnlyList<SliderStrategyDiagnostic> SliderStrategies { get; set; } = Array.Empty<SliderStrategyDiagnostic>();


	public AbilityAdaptation? Adaptation { get; set; }

	public AimMode Mode { get; set; }

	public IReadOnlyList<string> AdditionalLimits { get; set; } = Array.Empty<string>();


	public double TimingScale { get; set; } = 1.0;


	public IReadOnlyList<PlannedKeyInterval> KeyIntervals { get; set; } = Array.Empty<PlannedKeyInterval>();


	public AccuracyEstimate? AccuracyDetails { get; set; }

	public IReadOnlyList<TimingCandidate> TimingCandidates { get; set; } = Array.Empty<TimingCandidate>();


	public IReadOnlyList<double> PerceivedTimes { get; set; } = Array.Empty<double>();


	public IReadOnlyList<double> MovementStarts { get; set; } = Array.Empty<double>();


	public IReadOnlyList<SpinnerDiagnostic> SpinnerDiagnostics { get; set; } = Array.Empty<SpinnerDiagnostic>();


	public double EffectiveTimingSdMs => Profile.TimingSdMs * TimingScale;

	public double EffectiveTimingBiasMs => Profile.TimingBiasMs * TimingScale;

	public bool FullScoreTarget => TargetAccuracy == 100.0;

	public bool EstimatedAll300
	{
		get
		{
			AccuracyEstimate accuracyDetails = AccuracyDetails;
			if ((object)accuracyDetails != null && accuracyDetails.N300 == Map.Objects.Count)
			{
				return accuracyDetails.Accuracy == 100.0;
			}
			return false;
		}
	}

	public string FullScoreStatus
	{
		get
		{
			if (FullScoreTarget)
			{
				if (!EstimatedAll300)
				{
					return "limited";
				}
				return "estimated-all-300-unverified";
			}
			return "not-requested";
		}
	}

	public double TimingSafetyMarginMsReal => 10.0;

	public IReadOnlyList<ObjectEstimate> ObjectLimits => AccuracyDetails?.Objects.Where((ObjectEstimate o) => o.Value < 300).ToArray() ?? Array.Empty<ObjectEstimate>();

	public bool AccuracyTargetLimited
	{
		get
		{
			if (!FullScoreTarget)
			{
				return Math.Abs(EstimatedAccuracy - TargetAccuracy) > 2.0;
			}
			if (EstimatedAll300)
			{
				return AdditionalLimits.Count > 0;
			}
			return true;
		}
	}

	public IReadOnlyList<string> AccuracyLimitReasons
	{
		get
		{
			if (!AccuracyTargetLimited)
			{
				return Array.Empty<string>();
			}
			List<string> list = new List<string>(AdditionalLimits);
			if (FullScoreTarget)
			{
				list.AddRange(ObjectLimits.Select((ObjectEstimate o) => $"object:{o.ObjectIndex}:value:{o.Value}:{o.Reason}"));
			}
			if (AbilityConflicts > 0)
			{
				list.Add($"aim-conflicts:{AbilityConflicts}");
			}
			AccuracyEstimate accuracyDetails = AccuracyDetails;
			if ((object)accuracyDetails != null)
			{
				int num = accuracyDetails.Objects.Count((ObjectEstimate o) => Map.Objects[o.ObjectIndex].Kind == ObjectKind.Slider && o.Value < 300);
				int num2 = accuracyDetails.Objects.Count((ObjectEstimate o) => Map.Objects[o.ObjectIndex].Kind == ObjectKind.Spinner && o.Value < 300);
				if (num > 0)
				{
					list.Add($"slider-component-losses:{num}");
				}
				if (num2 > 0)
				{
					list.Add($"spinner-completion:{num2}");
				}
				if (accuracyDetails.Objects.Any((ObjectEstimate o) => o.Reason.Contains("notelock")))
				{
					list.Add("approximate-notelock");
				}
			}
			if (Math.Abs(NearestDiscreteAccuracy - TargetAccuracy) > 2.0)
			{
				list.Add("discrete-score-resolution");
			}
			if (!FullScoreTarget && TimingScale <= 0.150001)
			{
				list.Add("human-timing-floor");
			}
			list.Add("closest-tested-fixed-seed-plan");
			return list;
		}
	}

	public PlannedFrame At(double time)
	{
		if (Mode == AimMode.Mechanical)
		{
			return new PlannedFrame(time, MechanicalPlanner.Position(Map, Mods, time), 0);
		}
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
		if (num + 1 >= Frames.Count)
		{
			return Frames[num];
		}
		PlannedFrame plannedFrame = Frames[num];
		PlannedFrame plannedFrame2 = Frames[num + 1];
		return new PlannedFrame(time, Vec.Lerp(plannedFrame.Position, plannedFrame2.Position, Math.Clamp((time - plannedFrame.Time) / (plannedFrame2.Time - plannedFrame.Time), 0.0, 1.0)), plannedFrame.Keys);
	}
}
