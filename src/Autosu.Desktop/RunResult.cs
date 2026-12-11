using System;
using System.Collections.Generic;
using System.Linq;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record RunResult
{
	public RunResult(string map, string hash, string outcome, double targetAccuracy, double? estimatedAccuracy, double? actualAccuracy, int? misses, DateTimeOffset finishedAt, string? error = null)
	{
		Map = map;
		Hash = hash;
		Outcome = outcome;
		TargetAccuracy = targetAccuracy;
		EstimatedAccuracy = estimatedAccuracy;
		ActualAccuracy = actualAccuracy;
		Misses = misses;
		FinishedAt = finishedAt;
		Error = error;
	}

	public string Map { get; set; }

	public string Hash { get; set; }

	public string Outcome { get; set; }

	public double TargetAccuracy { get; set; }

	public double? EstimatedAccuracy { get; set; }

	public double? ActualAccuracy { get; set; }

	public int? Misses { get; set; }

	public DateTimeOffset FinishedAt { get; set; }

	public string? Error { get; set; }

	public void Deconstruct(out string Map, out string Hash, out string Outcome, out double TargetAccuracy, out double? EstimatedAccuracy, out double? ActualAccuracy, out int? Misses, out DateTimeOffset FinishedAt, out string? Error)
	{
		Map = this.Map;
		Hash = this.Hash;
		Outcome = this.Outcome;
		TargetAccuracy = this.TargetAccuracy;
		EstimatedAccuracy = this.EstimatedAccuracy;
		ActualAccuracy = this.ActualAccuracy;
		Misses = this.Misses;
		FinishedAt = this.FinishedAt;
		Error = this.Error;
	}

	public IReadOnlyList<ClockTrace> ClockTransitions { get; set; } = Array.Empty<ClockTrace>();


	public IReadOnlyList<ClockTrace> ClockTrace { get; set; } = Array.Empty<ClockTrace>();


	public IReadOnlyList<CursorTelemetry> CursorTrace { get; set; } = Array.Empty<CursorTelemetry>();


	public long MouseSends { get; set; }

	public CursorOwnershipSummary? CursorOwnership { get; set; }

	public PlaybackLoopSummary? PlaybackLoop { get; set; }

	public long SentPresses { get; set; }

	public long SentReleases { get; set; }

	public int? LastDispatchedObject { get; set; }

	public int OmittedSkippedKeys { get; set; }

	public Vec? FirstMouse { get; set; }

	public Vec? LastMouse { get; set; }

	public double? EffectiveTimingSdMs { get; set; }

	public double? EffectiveTimingBiasMs { get; set; }

	public IReadOnlyList<PreparationEvent> Preparation { get; set; } = Array.Empty<PreparationEvent>();


	public IReadOnlyList<PlaybackKeyLog> InputTiming { get; set; } = Array.Empty<PlaybackKeyLog>();


	public IReadOnlyList<SkippedKey> SkippedKeys { get; set; } = Array.Empty<SkippedKey>();


	public string ClockSource { get; set; } = "";


	public string EnvironmentKey { get; set; } = "";


	public double PlaybackLeadMsReal { get; set; }

	public bool ExperimentalTiming { get; set; }

	public bool OfflineOnly { get; set; }

	public Mods RequestedMods { get; set; }

	public Mods Mods { get; set; }

	public IReadOnlyList<PlannedKeyInterval> KeyIntervals { get; set; } = Array.Empty<PlannedKeyInterval>();


	public IReadOnlyList<string> AccuracyLimitReasons { get; set; } = Array.Empty<string>();


	public IReadOnlyList<TimingCandidate> TimingCandidates { get; set; } = Array.Empty<TimingCandidate>();


	public AccuracyEstimate? PlanningJudgements { get; set; }

	public int? ActualN300 { get; set; }

	public int? ActualN100 { get; set; }

	public int? ActualN50 { get; set; }

	public Guid RunId { get; set; } = Guid.NewGuid();


	public OpeningOptions Opening { get; set; } = new OpeningOptions();


	public IReadOnlyList<OpeningDiagnostic> OpeningDiagnostics { get; set; } = Array.Empty<OpeningDiagnostic>();


	public IReadOnlyList<SliderStrategyDiagnostic> SliderStrategies { get; set; } = Array.Empty<SliderStrategyDiagnostic>();


	public int IntroSkips { get; set; }

	public int NavigationImeClosures { get; set; }

	public int? ObservedResultMods { get; set; }

	public string? StyleVersion { get; set; }

	public AccuracyPolicy? AccuracyPolicy { get; set; }

	public int? AccuracySeed { get; set; }

	public Guid QueueItemId { get; set; }

	public double UserFixedTarget { get; set; }

	public bool DiagnosticsTruncated { get; set; }

	public AbilityAdaptation? Adaptation { get; set; }

	public DisplayLayout? Display { get; set; }

	public LayoutDiagnostic? DisplayDiagnostic { get; set; }

	public AimMode Mode { get; set; }

	public ControlMode Control { get; set; }

	public AimMode PreferredMode { get; set; }

	public MotionPeaks? PlannedMotionPeaks { get; set; }

	public IReadOnlyList<MotionLimit> MotionLimits { get; set; } = Array.Empty<MotionLimit>();


	public int AuxiliaryPresses => OpeningDiagnostics.Count((OpeningDiagnostic d) => d.Event == "automatic-skip" && d.Reason == "one owned Space pulse");

	public ExecutionStrategy Strategy => ExecutionPolicy.For(Mods);

	public RunCompletion Completion { get; set; }

	public ResultAvailability ScoreAvailability
	{
		get
		{
			double? actualAccuracy = ActualAccuracy;
			if (actualAccuracy.HasValue)
			{
				double valueOrDefault = actualAccuracy.GetValueOrDefault();
				if (valueOrDefault >= 0.0 && valueOrDefault <= 100.0 && ActualN300 >= 0 && ActualN100 >= 0 && ActualN50 >= 0 && Misses >= 0 && ExpectedObjects > 0 && ExpectedObjects == ActualN300 + ActualN100 + ActualN50 + Misses)
				{
					if (Client == GameClientKind.Lazer)
					{
						LazerComponents? actualComponents = ActualComponents;
						if ((object)actualComponents == null || !actualComponents.Available)
						{
							goto IL_01e5;
						}
					}
					return ResultAvailability.Verified;
				}
			}
			goto IL_01e5;
			IL_01e5:
			return ResultAvailability.Unavailable;
		}
	}

	public string InputPolicy => Control switch
	{
		ControlMode.AimOnly => "mouse-only-human", 
		ControlMode.KeysOnly => "keyboard-only-cursor-gated", 
		_ => ExecutionPolicy.SoftwareInput(Mods) ? "full-automation" : "native-practice-watching", 
	};

	public int? TapTargetCount { get; set; }

	public bool KeysOnlyTargetEnabled { get; set; }

	public KeysOnlyAccuracySummary? KeysOnlyAccuracy { get; set; }

	public KeysOnlyJitterSummary? KeysOnlyJitter { get; set; }

	public double? KeysOnlyDelayMsReal { get; set; }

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

	public string KeysOnlyTargetStatus
	{
		get
		{
			if (Control == ControlMode.KeysOnly && KeysOnlyTargetEnabled)
			{
				if (ScoreAvailability == ResultAvailability.Verified)
				{
					if (TargetAccuracy != 100.0)
					{
						if (!(Math.Abs(ActualAccuracy.Value - TargetAccuracy) <= 2.0))
						{
							return "outside-two-points";
						}
						return "within-two-points";
					}
					if (ActualN300 == ExpectedObjects && ActualN100 == 0 && ActualN50 == 0 && Misses == 0)
					{
						if (Client != GameClientKind.Lazer)
						{
							goto IL_0134;
						}
						if (ActualAccuracy == 100.0)
						{
							LazerComponents? actualComponents = ActualComponents;
							if ((object)actualComponents != null && actualComponents.AllCollected)
							{
								goto IL_0134;
							}
						}
					}
					return "not-all-300";
				}
				return "unverified";
			}
			return "not-requested";
			IL_0134:
			return "actual-all-300";
		}
	}

	public bool Successful
	{
		get
		{
			if (Control != ControlMode.KeysOnly)
			{
				if (Control != ControlMode.AimOnly)
				{
					if (Strategy != 0)
					{
						if (Strategy != ExecutionStrategy.Practice)
						{
							if (Outcome == "观看完成")
							{
								return Completion == RunCompletion.WatchingFinished;
							}
							return false;
						}
						if (Outcome == "练习完成")
						{
							return Completion == RunCompletion.PracticeFinished;
						}
						return false;
					}
					if (Outcome == "完成")
					{
						if (Mode != 0)
						{
							return ActualAccuracy >= 98.0;
						}
						return true;
					}
					return false;
				}
				if (Outcome == "仅瞄准练习完成")
				{
					return Completion == RunCompletion.AimOnlyFinished;
				}
				return false;
			}
			if (Outcome == "仅按键练习完成")
			{
				return Completion == RunCompletion.KeysOnlyFinished;
			}
			return false;
		}
	}

	public double? EffectiveTarget
	{
		get
		{
			if (Control != ControlMode.KeysOnly)
			{
				if (Control == ControlMode.FullAutomation && Strategy == ExecutionStrategy.Software)
				{
					return (Mode == AimMode.Mechanical) ? 100.0 : TargetAccuracy;
				}
				return null;
			}
			if (!KeysOnlyTargetEnabled)
			{
				return null;
			}
			return TargetAccuracy;
		}
	}

	public string MechanicalStatus
	{
		get
		{
			if (Control == ControlMode.FullAutomation && Strategy == ExecutionStrategy.Software && Mode == AimMode.Mechanical)
			{
				if (!(Outcome != "完成") && ActualAccuracy.HasValue && ActualN300.HasValue && ActualN100.HasValue && ActualN50.HasValue && Misses.HasValue && ExpectedObjects == ActualN300 + ActualN100 + ActualN50 + Misses)
				{
					if (ActualN300 == ExpectedObjects && ActualN100 == 0 && ActualN50 == 0 && Misses == 0)
					{
						if (Client != GameClientKind.Lazer)
						{
							goto IL_0279;
						}
						if (ActualAccuracy == 100.0)
						{
							LazerComponents? actualComponents = ActualComponents;
							if ((object)actualComponents != null && actualComponents.AllCollected)
							{
								goto IL_0279;
							}
						}
					}
					if (!(ActualAccuracy >= 98.0))
					{
						return "below-98";
					}
					return "at-least-98";
				}
				return "unverified";
			}
			return "not-requested";
			IL_0279:
			return "all-300";
		}
	}

	public GameClientKind Client { get; set; } = GameClientKind.Stable;


	public string? ClientVersion { get; set; }

	public LazerComponents? ActualComponents { get; set; }

	public int? ExpectedObjects { get; set; }

	public string FullScoreStatus
	{
		get
		{
			if (Control == ControlMode.FullAutomation && Strategy == ExecutionStrategy.Software && TargetAccuracy == 100.0)
			{
				if (ActualN300.HasValue)
				{
					if (Outcome == "完成" && ActualN300 == ExpectedObjects && ActualN100 == 0 && ActualN50 == 0 && Misses == 0)
					{
						if (Client != GameClientKind.Lazer)
						{
							goto IL_0121;
						}
						if (ActualAccuracy == 100.0)
						{
							LazerComponents? actualComponents = ActualComponents;
							if ((object)actualComponents != null && actualComponents.AllCollected)
							{
								goto IL_0121;
							}
						}
					}
					return "not-all-300";
				}
				return "unverified";
			}
			return "not-requested";
			IL_0121:
			return "actual-all-300";
		}
	}

	public IReadOnlyList<EntryDiagnostic> Entries { get; set; } = Array.Empty<EntryDiagnostic>();


	public double? OriginalStars { get; set; }

	public string? StarSource { get; set; }

	public int? StarDatabaseVersion { get; set; }

	public bool? OriginalSixStarsOrLess
	{
		get
		{
			double? originalStars = OriginalStars;
			if (originalStars.HasValue)
			{
				double valueOrDefault = originalStars.GetValueOrDefault();
				return valueOrDefault <= 6.0;
			}
			return null;
		}
	}
}
