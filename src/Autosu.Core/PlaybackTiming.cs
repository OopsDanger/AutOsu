using System;

namespace Autosu.Core;

public sealed record PlaybackTiming
{
	public bool Enabled { get; set; }

	public bool Verified { get; set; }

	public double LeadMsReal { get; set; }

	public double CandidateLeadMsReal { get; set; } = 6.0;


	public string EnvironmentKey { get; set; } = "";


	public string ClockSource { get; set; } = "";


	public string EvidenceReport { get; set; } = "";


	public string EvidenceReplaySha256 { get; set; } = "";


	public double Resolve(string environment, string source, HumanProfile profile, double? offlineOverride = null)
	{
		double num = offlineOverride ?? (Enabled ? LeadMsReal : 0.0);
		bool flag = !double.IsFinite(num);
		if (!flag)
		{
			bool flag2 = ((num < 0.0 || num > 30.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("Playback lead must be 0..30 real milliseconds.");
		}
		if (num > profile.ReactionDelayMs * 0.8)
		{
			throw new ArgumentException("Playback lead exceeds the visibility reaction margin.");
		}
		if (!offlineOverride.HasValue && Enabled && (!Verified || EnvironmentKey != environment || ClockSource != source))
		{
			throw new InvalidOperationException("播放补偿尚未通过当前环境校准，已阻止输入。默认关闭；候选值不是已验证设置。");
		}
		return num;
	}

	public static double SampleTime(double rawSongTime, Mods mods, double leadMsReal)
	{
		return rawSongTime + leadMsReal * ModRules.Rate(mods);
	}
}
