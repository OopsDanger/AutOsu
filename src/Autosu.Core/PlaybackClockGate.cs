using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class PlaybackClockGate
{
	[CompilerGenerated]
	private string _003Chash_003EP;

	[CompilerGenerated]
	private Mods _003Cmods_003EP;

	[CompilerGenerated]
	private double _003CfirstObject_003EP;

	[CompilerGenerated]
	private long _003CafterSequence_003EP;

	[CompilerGenerated]
	private double _003CstartupBudgetMs_003EP;

	private ClockObservation? previous;

	private ClockObservation? stableFirst;

	private int stableCount;

	private double began;

	private double matchingBegan;

	private bool hitSent;

	private bool startupResetUsed;

	private bool introSkipUsed;

	private bool negativeIntroSkipUsed;

	public PlaybackPhase Phase { get; private set; }

	public PlaybackClockGate(string hash, Mods mods, double firstObject, long afterSequence, double startupBudgetMs = 20000.0)
	{
		_003Chash_003EP = hash;
		_003Cmods_003EP = mods;
		_003CfirstObject_003EP = firstObject;
		_003CafterSequence_003EP = afterSequence;
		_003CstartupBudgetMs_003EP = startupBudgetMs;
		began = -1.0;
		matchingBegan = -1.0;
	}

	public void MarkPlaying(bool pressed)
	{
		Phase = PlaybackPhase.Playing;
		hitSent |= pressed;
	}

	public ClockDecision Step(ClockObservation s, double wallMs, double sampleAge, double advanceAge, double frequency)
	{
		if (began < 0.0)
		{
			began = wallMs;
		}
		if (Phase == PlaybackPhase.Stopped)
		{
			return new ClockDecision(Phase, Rejoin: false, "already stopped");
		}
		if (Phase == PlaybackPhase.Finished)
		{
			return new ClockDecision(Phase, Rejoin: false, "result screen");
		}
		if (s.Context.State == 7)
		{
			if (Phase != 0 && s.Sequence > _003CafterSequence_003EP && ResultIdentity.Matches(s.Context, _003Chash_003EP, _003Cmods_003EP))
			{
				Phase = PlaybackPhase.Finished;
				return new ClockDecision(Phase, Rejoin: false, "legal result transition");
			}
			return Stop("unexpected result identity");
		}
		if (sampleAge > 250.0)
		{
			return Stop("stale clock");
		}
		if (s.Sequence <= _003CafterSequence_003EP || s.Context.State != 2 || !string.Equals(s.Context.Hash, _003Chash_003EP, StringComparison.OrdinalIgnoreCase) || ModRules.Normalize(s.Context.Mods) != ModRules.Normalize(_003Cmods_003EP))
		{
			if (Phase != 0)
			{
				return Stop("clock context changed");
			}
			stableCount = 0;
			stableFirst = null;
			if (!(wallMs - began > 3000.0))
			{
				return new ClockDecision(Phase, Rejoin: false, "waiting for current run");
			}
			return Stop("startup context timeout");
		}
		if (matchingBegan < 0.0)
		{
			matchingBegan = wallMs;
		}
		if (previous?.Sequence == s.Sequence)
		{
			if (Phase == PlaybackPhase.WaitingClock && wallMs - matchingBegan > _003CstartupBudgetMs_003EP)
			{
				return Stop("startup progression timeout");
			}
			if (Phase != 0 && advanceAge > 90.0)
			{
				Phase = PlaybackPhase.Paused;
				return new ClockDecision(Phase, Rejoin: false, "clock frozen");
			}
			return new ClockDecision(Phase, Rejoin: false, "same sample");
		}
		ClockObservation clockObservation = previous;
		previous = s;
		double num = (((object)clockObservation == null) ? 0.0 : ((double)(s.Received - clockObservation.Received) * 1000.0 / frequency));
		double num2 = (((object)clockObservation == null) ? 0.0 : (s.Raw - clockObservation.Raw));
		bool flag = (object)clockObservation != null && (num2 < -20.0 || num2 > num * ModRules.Rate(_003Cmods_003EP) + 100.0);
		bool flag2 = (object)clockObservation != null && (clockObservation.Epoch != s.Epoch || clockObservation.Source != s.Source);
		if (Phase == PlaybackPhase.WaitingClock)
		{
			if (wallMs - matchingBegan > _003CstartupBudgetMs_003EP)
			{
				return Stop("startup synchronization timeout");
			}
			if (s.Context.Paused.GetValueOrDefault() || flag || flag2)
			{
				stableCount = 0;
				stableFirst = null;
			}
			if (s.Context.Paused.GetValueOrDefault())
			{
				return new ClockDecision(Phase, Rejoin: false, "paused startup");
			}
			if ((object)stableFirst == null)
			{
				stableFirst = s;
			}
			stableCount++;
			if (stableCount >= 3 && (double)(s.Received - stableFirst.Received) * 1000.0 / frequency >= 32.0 && s.Raw > stableFirst.Raw)
			{
				Phase = PlaybackPhase.Joining;
				return new ClockDecision(Phase, Rejoin: true, "startup synchronized");
			}
			return new ClockDecision(Phase, Rejoin: false, "collecting startup samples");
		}
		if (flag && !hitSent && !negativeIntroSkipUsed && (object)clockObservation != null && clockObservation.Raw < 0.0 && num2 > 100.0 && s.Raw >= 0.0 && s.Raw <= 100.0 && s.Raw < _003CfirstObject_003EP && s.Source == clockObservation.Source && !s.Context.Paused.GetValueOrDefault())
		{
			negativeIntroSkipUsed = true;
			Phase = PlaybackPhase.WaitingClock;
			began = wallMs;
			matchingBegan = wallMs;
			stableFirst = s;
			stableCount = 1;
			return new ClockDecision(Phase, Rejoin: false, "legal negative intro skip; synchronizing");
		}
		if (flag && !hitSent && !introSkipUsed && (object)clockObservation != null && clockObservation.Raw >= 0.0 && num2 > 100.0 && s.Raw <= _003CfirstObject_003EP && s.Source == clockObservation.Source && !s.Context.Paused.GetValueOrDefault())
		{
			introSkipUsed = true;
			Phase = PlaybackPhase.WaitingClock;
			began = wallMs;
			matchingBegan = wallMs;
			stableFirst = s;
			stableCount = 1;
			return new ClockDecision(Phase, Rejoin: false, "legal intro skip; synchronizing");
		}
		if (flag2)
		{
			return Stop("epoch or clock source changed");
		}
		if (flag)
		{
			if (!hitSent && !startupResetUsed && s.Raw < 0.0 && clockObservation.Raw >= 0.0 && wallMs - began <= 3000.0)
			{
				startupResetUsed = true;
				Phase = PlaybackPhase.WaitingClock;
				stableFirst = s;
				stableCount = 1;
				return new ClockDecision(Phase, Rejoin: false, "negative preroll reset");
			}
			return Stop($"raw discontinuity: {clockObservation.Raw:F3} -> {s.Raw:F3}; wall={num:F3}ms; reset={s.ResetReason}");
		}
		if (s.Context.Paused.GetValueOrDefault() || advanceAge > 90.0)
		{
			Phase = PlaybackPhase.Paused;
			return new ClockDecision(Phase, Rejoin: false, "paused or frozen");
		}
		if (Phase == PlaybackPhase.Paused)
		{
			Phase = PlaybackPhase.Joining;
			return new ClockDecision(Phase, Rejoin: true, "resume synchronized");
		}
		if ((object)clockObservation != null && Math.Abs(s.Estimated - clockObservation.Estimated - num * ModRules.Rate(_003Cmods_003EP)) > 20.0)
		{
			Phase = PlaybackPhase.Joining;
			return new ClockDecision(Phase, Rejoin: true, "estimate reanchor");
		}
		return new ClockDecision(Phase, Rejoin: false, "progressing");
		ClockDecision Stop(string reason)
		{
			Phase = PlaybackPhase.Stopped;
			return new ClockDecision(Phase, Rejoin: false, reason);
		}
	}
}
