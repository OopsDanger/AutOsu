using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class QueueItem
{
	private AimMode mode;

	private string estimate = "待规划";

	public Guid Id { get; set; } = Guid.NewGuid();


	public bool Completed { get; set; }

	public required Beatmap Map { get; set; }

	public double? OriginalStars { get; set; }

	public string Title => Map.Display;

	public AimMode Mode
	{
		get
		{
			return mode;
		}
		set
		{
			if (mode != value)
			{
				mode = value;
				if (SoftwareControlled)
				{
					RunTarget = null;
					Estimate = "待规划";
					Limits = "";
				}
			}
		}
	}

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


	public bool SoftwareControlled
	{
		get
		{
			try
			{
				return ExecutionPolicy.SoftwareInput(ParseMods(ModsText));
			}
			catch (ArgumentException)
			{
				return true;
			}
		}
	}

	public string ModeText
	{
		get
		{
			if (Control != ControlMode.KeysOnly)
			{
				if (Control != ControlMode.AimOnly)
				{
					if (SoftwareControlled)
					{
						if (Mode != AimMode.Mechanical)
						{
							return "人手";
						}
						return "机械";
					}
					return ModSelection.FromMods(ParseMods(ModsText)).Special;
				}
				return "仅瞄准";
			}
			return "仅按键";
		}
	}

	public string ModsText { get; set; } = "NF";


	public double Accuracy { get; set; } = 85.0;


	public double? RunTarget { get; set; }

	public string TargetDisplay
	{
		get
		{
			double? runTarget;
			if (Control != ControlMode.KeysOnly)
			{
				if (Control == ControlMode.FullAutomation)
				{
					if (SoftwareControlled)
					{
						if (Mode != AimMode.Mechanical)
						{
							runTarget = RunTarget;
							if (runTarget.HasValue)
							{
								double valueOrDefault = runTarget.GetValueOrDefault();
								return $"{valueOrDefault:F1} 本局";
							}
							return $"{Accuracy:F1}";
						}
						return "100";
					}
					return "—";
				}
				return "不适用";
			}
			if (!KeysOnlyTargetEnabled)
			{
				return "不适用";
			}
			runTarget = RunTarget;
			if (runTarget.HasValue)
			{
				double valueOrDefault2 = runTarget.GetValueOrDefault();
				return $"{valueOrDefault2:F1}";
			}
			return $"{Accuracy:F1}";
		}
	}

	public string Estimate
	{
		get
		{
			if (Control != ControlMode.KeysOnly || !KeysOnlyTargetEnabled)
			{
				if (Control != 0 || !SoftwareControlled)
				{
					return "不适用";
				}
				return estimate;
			}
			return "动态";
		}
		set
		{
			estimate = value;
		}
	}

	public string Limits { get; set; } = "";


	public string Outcome { get; set; } = "等待";


	public string? FileIssue { get; set; }

	public QueueRequest Request()
	{
		if (FileIssue != null)
		{
			throw new InvalidOperationException(FileIssue);
		}
		return new QueueRequest(Map.FilePath, ParseMods(ModsText), Accuracy, Map.Hash, Mode)
		{
			Client = Map.Client,
			OriginalStars = OriginalStars,
			Id = Id,
			Completed = Completed,
			Control = Control,
			KeysOnlyTargetEnabled = KeysOnlyTargetEnabled,
			KeysOnlyDelayMsReal = KeysOnlyDelayMsReal,
			KeysOnlyJitterDirection = KeysOnlyJitterDirection,
			KeysOnlyJitterShape = KeysOnlyJitterShape,
			KeysOnlyJitterPeakMsReal = KeysOnlyJitterPeakMsReal,
			KeysOnlyTailLiftMsReal = KeysOnlyTailLiftMsReal,
			KeysOnlyTailLateMsReal = KeysOnlyTailLateMsReal,
			KeysOnlyEarlyMsReal = KeysOnlyEarlyMsReal,
			KeysOnlyFallbackMsReal = KeysOnlyFallbackMsReal,
			KeysOnlyFallbackMaxMsReal = KeysOnlyFallbackMaxMsReal,
			KeysOnlyHoldMsReal = KeysOnlyHoldMsReal,
			KeysOnlyHoldPeakMsReal = KeysOnlyHoldPeakMsReal,
			KeysOnlyManualSpinner = KeysOnlyManualSpinner,
			HitKeyUsage = HitKeyUsage,
			CustomHitKeys = CustomHitKeys,
			HitKeyFirst = HitKeyFirst,
			HitKeySecond = HitKeySecond
		};
	}

	public QueueRequest StoredRequest()
	{
		Mods mods;
		try
		{
			mods = ParseMods(ModsText);
		}
		catch (ArgumentException)
		{
			mods = Mods.None;
		}
		return new QueueRequest(Map.FilePath, mods, Accuracy, Map.Hash, Mode)
		{
			Client = Map.Client,
			OriginalStars = OriginalStars,
			Id = Id,
			Completed = Completed,
			Control = Control,
			KeysOnlyTargetEnabled = KeysOnlyTargetEnabled,
			KeysOnlyDelayMsReal = KeysOnlyDelayMsReal,
			KeysOnlyJitterDirection = KeysOnlyJitterDirection,
			KeysOnlyJitterShape = KeysOnlyJitterShape,
			KeysOnlyJitterPeakMsReal = KeysOnlyJitterPeakMsReal,
			KeysOnlyTailLiftMsReal = KeysOnlyTailLiftMsReal,
			KeysOnlyTailLateMsReal = KeysOnlyTailLateMsReal,
			KeysOnlyEarlyMsReal = KeysOnlyEarlyMsReal,
			KeysOnlyHoldMsReal = KeysOnlyHoldMsReal,
			KeysOnlyHoldPeakMsReal = KeysOnlyHoldPeakMsReal,
			KeysOnlyManualSpinner = KeysOnlyManualSpinner,
			HitKeyUsage = HitKeyUsage,
			CustomHitKeys = CustomHitKeys,
			HitKeyFirst = HitKeyFirst,
			HitKeySecond = HitKeySecond
		};
	}

	public static Mods ParseMods(string text)
	{
		return ModSelection.Parse(text);
	}
}
