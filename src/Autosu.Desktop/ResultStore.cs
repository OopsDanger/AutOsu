using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class ResultStore
{
	private static readonly List<(RunResult Result, string Directory, bool Detailed)> pending = new List<(RunResult, string, bool)>();

	public static event Action<RunResult>? Retried;

	public static async Task RetryPending()
	{
		(RunResult Result, string Directory, bool Detailed)[] array = pending.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			(RunResult Result, string Directory, bool Detailed) entry = array[i];
			await Write(entry.Result, entry.Directory, entry.Detailed);
			pending.Remove(entry);
			ResultStore.Retried?.Invoke(entry.Result);
		}
	}

	public static string Redact(string? message)
	{
		string text = Regex.Replace(message ?? "", "(?i)(?:\\b[a-z]:[\\\\/]|\\\\\\\\)[^\\r\\n\"<>]*", "[local path]");
		string[] array = new string[2]
		{
			Environment.UserName,
			Environment.MachineName
		};
		foreach (string text2 in array)
		{
			if (text2.Length >= 3)
			{
				text = Regex.Replace(text, Regex.Escape(text2), "[local identity]", RegexOptions.IgnoreCase);
			}
		}
		return text;
	}

	public static async Task Save(RunResult r, string directory, bool detailed)
	{
		RunResult r2 = r;
		try
		{
			await Write(r2, directory, detailed);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			int num = pending.FindIndex(((RunResult Result, string Directory, bool Detailed) x) => x.Result.RunId == r2.RunId);
			if (num < 0)
			{
				pending.Add((r2, directory, detailed));
			}
			else
			{
				pending[num] = (r2, directory, detailed);
			}
			throw new IOException("成绩未能落盘，已保留在内存；队列停止。请修复磁盘或权限后点击重试保存，勿关闭软件。", ex);
		}
	}

	private static async Task Write(RunResult r, string directory, bool detailed)
	{
		Directory.CreateDirectory(directory);
		object detailedDiagnostics = (detailed ? new
		{
			InputTiming = r.InputTiming,
			SkippedKeys = r.SkippedKeys,
			CursorTrace = r.CursorTrace,
			KeyIntervals = r.KeyIntervals,
			ClockTransitions = r.ClockTransitions,
			Clock = r.ClockTrace.Select((ClockTrace t) => new
			{
				t.WallMs,
				t.Phase,
				t.Reason,
				t.Observation.Raw,
				t.Observation.Estimated,
				t.Observation.Source
			}),
			Entries = r.Entries
		} : null);
		byte[] array = JsonSerializer.SerializeToUtf8Bytes(SessionLog.Clean(new
		{
			SchemaVersion = 10,
			SessionId = AppLog.Current?.SessionId,
			Build = AppVersion.Display,
			RunId = r.RunId,
			Client = r.Client,
			ClientVersion = r.ClientVersion,
			ActualComponents = r.ActualComponents,
			RequestedMods = r.RequestedMods,
			FinishedAt = r.FinishedAt,
			Control = r.Control,
			InputPolicy = r.InputPolicy,
			TapTargetCount = r.TapTargetCount,
			KeysOnlyTargetEnabled = r.KeysOnlyTargetEnabled,
			KeysOnlyTargetStatus = r.KeysOnlyTargetStatus,
			KeysOnlyAccuracy = r.KeysOnlyAccuracy,
			KeysOnlyDelayMsReal = r.KeysOnlyDelayMsReal,
			KeysOnlyJitter = r.KeysOnlyJitter,
			PreferredMode = r.PreferredMode,
			MotionLimits = r.MotionLimits,
			PlannedMotionPeaks = r.PlannedMotionPeaks,
			AuxiliaryPresses = r.AuxiliaryPresses,
			Strategy = r.Strategy,
			Completion = r.Completion,
			ScoreAvailability = r.ScoreAvailability,
			Successful = r.Successful,
			Opening = r.Opening,
			OpeningDiagnostics = r.OpeningDiagnostics,
			SliderStrategies = r.SliderStrategies,
			IntroSkips = r.IntroSkips,
			StyleVersion = r.StyleVersion,
			QueueItemId = r.QueueItemId,
			UserFixedTarget = r.UserFixedTarget,
			AccuracyPolicy = r.AccuracyPolicy,
			AccuracySeed = r.AccuracySeed,
			DiagnosticsTruncated = r.DiagnosticsTruncated,
			SkippedEventCount = r.SkippedKeys.Count + r.OmittedSkippedKeys,
			OmittedSkippedKeys = r.OmittedSkippedKeys,
			SkippedEvents = r.SkippedKeys.Take(1024),
			Map = r.Map,
			Hash = r.Hash,
			Outcome = r.Outcome,
			TargetAccuracy = r.TargetAccuracy,
			EffectiveTarget = r.EffectiveTarget,
			Mode = r.Mode,
			EstimatedAccuracy = r.EstimatedAccuracy,
			ActualAccuracy = r.ActualAccuracy,
			PlaybackLoop = r.PlaybackLoop,
			CursorOwnership = r.CursorOwnership,
			MouseSends = r.MouseSends,
			SentPresses = r.SentPresses,
			SentReleases = r.SentReleases,
			LastDispatchedObject = r.LastDispatchedObject,
			PlannedPresses = r.KeyIntervals.Count,
			Display = r.Display,
			DisplayDiagnostic = r.DisplayDiagnostic,
			ActualN300 = r.ActualN300,
			ActualN100 = r.ActualN100,
			ActualN50 = r.ActualN50,
			Misses = r.Misses,
			ExpectedObjects = r.ExpectedObjects,
			FullScoreStatus = r.FullScoreStatus,
			MechanicalStatus = r.MechanicalStatus,
			Mods = r.Mods,
			ObservedResultMods = r.ObservedResultMods,
			OriginalStars = r.OriginalStars,
			Adaptation = r.Adaptation,
			NavigationImeClosures = r.NavigationImeClosures,
			Preparation = from p in r.Preparation.TakeLast(32)
				select new
				{
					StageName = p.StageName,
					Message = Redact(p.Message),
					At = p.At,
					GameState = p.GameState,
					StateAgeMs = p.StateAgeMs
				},
			Error = Redact(r.Error),
			Limits = r.AccuracyLimitReasons.Select(Redact),
			DetailedDiagnostics = detailedDiagnostics
		}), App.JsonOptions);
		if (array.Length > 20971520)
		{
			array = JsonSerializer.SerializeToUtf8Bytes(new
			{
				SchemaVersion = 10,
				RunId = r.RunId,
				Client = r.Client,
				ClientVersion = r.ClientVersion,
				ActualComponents = r.ActualComponents,
				RequestedMods = r.RequestedMods,
				QueueItemId = r.QueueItemId,
				Map = r.Map,
				Hash = r.Hash,
				Mode = r.Mode,
				Mods = r.Mods,
				Control = r.Control,
				InputPolicy = r.InputPolicy,
				TapTargetCount = r.TapTargetCount,
				KeysOnlyTargetEnabled = r.KeysOnlyTargetEnabled,
				KeysOnlyTargetStatus = r.KeysOnlyTargetStatus,
				KeysOnlyAccuracy = r.KeysOnlyAccuracy,
				KeysOnlyDelayMsReal = r.KeysOnlyDelayMsReal,
				KeysOnlyJitter = r.KeysOnlyJitter,
				PreferredMode = r.PreferredMode,
				MotionLimits = r.MotionLimits,
				PlannedMotionPeaks = r.PlannedMotionPeaks,
				AuxiliaryPresses = r.AuxiliaryPresses,
				Strategy = r.Strategy,
				Completion = r.Completion,
				Successful = r.Successful,
				ScoreAvailability = r.ScoreAvailability,
				Outcome = r.Outcome,
				UserFixedTarget = r.UserFixedTarget,
				TargetAccuracy = r.TargetAccuracy,
				EffectiveTarget = r.EffectiveTarget,
				EstimatedAccuracy = r.EstimatedAccuracy,
				ActualAccuracy = r.ActualAccuracy,
				ActualN300 = r.ActualN300,
				ActualN100 = r.ActualN100,
				ActualN50 = r.ActualN50,
				Misses = r.Misses,
				ExpectedObjects = r.ExpectedObjects,
				DiagnosticsTruncated = true
			}, App.JsonOptions);
		}
		if (array.Length > 20971520)
		{
			throw new IOException("结果摘要超过 20MiB 容量，尚未写入；结果保留在内存，请导出并检查诊断容量。");
		}
		string file = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.json");
		await File.WriteAllBytesAsync(file + ".tmp", array);
		File.Move(file + ".tmp", file);
		AppLog.Info("result", "Run summary saved", new
		{
			RunId = r.RunId,
			Hash = r.Hash,
			Mode = r.Mode,
			Mods = r.Mods,
			Outcome = r.Outcome,
			TargetAccuracy = r.TargetAccuracy,
			EstimatedAccuracy = r.EstimatedAccuracy,
			ActualAccuracy = r.ActualAccuracy,
			ActualN300 = r.ActualN300,
			ActualN100 = r.ActualN100,
			ActualN50 = r.ActualN50,
			Misses = r.Misses,
			CursorOwnership = r.CursorOwnership,
			MouseSends = r.MouseSends,
			SentPresses = r.SentPresses,
			SentReleases = r.SentReleases,
			LastDispatchedObject = r.LastDispatchedObject,
			Skipped = r.SkippedKeys.Count
		});
		string keysOnlyTargetStatus = r.KeysOnlyTargetStatus;
		if ((!(keysOnlyTargetStatus == "outside-two-points") && !(keysOnlyTargetStatus == "not-all-300")) || 1 == 0)
		{
			if (r.Control != 0 || r.Strategy != 0)
			{
				return;
			}
			double? actualAccuracy = r.ActualAccuracy;
			if (!actualAccuracy.HasValue)
			{
				return;
			}
			double valueOrDefault = actualAccuracy.GetValueOrDefault();
			if (!((r.Mode == AimMode.Mechanical) ? (valueOrDefault < 98.0) : ((r.TargetAccuracy == 100.0) ? (r.FullScoreStatus != "actual-all-300") : (Math.Abs(valueOrDefault - r.TargetAccuracy) > 2.0))))
			{
				return;
			}
		}
		AppLog.Current?.Event("Warning", "accuracy", "Actual result outside target acceptance", new
		{
			RunId = r.RunId,
			TargetAccuracy = r.TargetAccuracy,
			Actual = r.ActualAccuracy,
			FullScoreStatus = r.FullScoreStatus,
			MechanicalStatus = r.MechanicalStatus,
			KeysOnlyTargetStatus = r.KeysOnlyTargetStatus
		});
	}
}
