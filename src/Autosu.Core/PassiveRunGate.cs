using System;

namespace Autosu.Core;

public sealed class PassiveRunGate
{
	private readonly string hash;

	private readonly Mods mods;

	private readonly double first;

	private readonly double last;

	private readonly PlaybackClockGate clock;

	private bool synchronized;

	private bool started;

	private bool reachedEnd;

	private double? resultLoadingAt;

	public bool Completed { get; private set; }

	public bool FirstObjectReached => started;

	public PassiveRunGate(string hash, Mods mods, double first, double last, long afterSequence, ControlMode control = ControlMode.FullAutomation)
	{
		ExecutionPolicy.Validate(control, mods);
		if (control == ControlMode.FullAutomation && ExecutionPolicy.SoftwareInput(mods))
		{
			throw new ArgumentException("A passive run requires practice or watching Mods.");
		}
		this.hash = hash;
		this.mods = ModRules.Normalize(mods);
		this.first = first;
		this.last = last;
		clock = new PlaybackClockGate(hash, this.mods, first, afterSequence);
	}

	public ClockDecision Step(ClockObservation observation, double wallMs, double sampleAge, double advanceAge, double frequency)
	{
		if (!double.IsFinite(observation.Raw) || !double.IsFinite(observation.Estimated) || !double.IsFinite(wallMs) || !double.IsFinite(sampleAge) || frequency <= 0.0)
		{
			return new ClockDecision(PlaybackPhase.Stopped, Rejoin: false, "invalid clock data");
		}
		GameSnapshot context = observation.Context;
		int state = context.State;
		if ((state == 5 || state == 7) ? true : false)
		{
			if (sampleAge > 250.0)
			{
				return new ClockDecision(PlaybackPhase.Stopped, Rejoin: false, "stale terminal state");
			}
			if (context.Client == GameClientKind.Lazer && context.State == 7 && synchronized && started && reachedEnd && context.Hash.Equals(hash, StringComparison.OrdinalIgnoreCase) && context.Mods == Mods.None && mods != 0)
			{
				double valueOrDefault = resultLoadingAt.GetValueOrDefault();
				if (!resultLoadingAt.HasValue)
				{
					valueOrDefault = wallMs;
					resultLoadingAt = valueOrDefault;
				}
				if (wallMs - resultLoadingAt <= 3000.0)
				{
					return new ClockDecision(PlaybackPhase.WaitingResult, Rejoin: false, "loading current lazer result; no input");
				}
			}
			bool flag = ((context.State == 7) ? ResultIdentity.Matches(context, hash, mods) : (ExecutionPolicy.For(mods) == ExecutionStrategy.Watching && string.Equals(context.Hash, hash, StringComparison.OrdinalIgnoreCase) && (ModRules.Normalize(context.Mods) == mods || (ExecutionPolicy.For(mods) == ExecutionStrategy.Watching && ModRules.Normalize(context.Mods) == (mods & ~(Mods.AT | Mods.CM))))));
			if (!synchronized || !started || !reachedEnd || !flag)
			{
				return new ClockDecision(PlaybackPhase.Stopped, Rejoin: false, "early exit or unexpected terminal identity");
			}
			Completed = true;
			return new ClockDecision(PlaybackPhase.Finished, Rejoin: false, (context.State == 7) ? "normal result transition" : "normal return to song select");
		}
		ClockDecision clockDecision = clock.Step(observation, wallMs, sampleAge, advanceAge, frequency);
		PlaybackPhase phase = clockDecision.Phase;
		if ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Stopped) ? true : false)
		{
			return clockDecision;
		}
		if (synchronized && started && observation.Raw >= last)
		{
			reachedEnd = true;
		}
		if (clockDecision.Phase == PlaybackPhase.Paused)
		{
			return clockDecision;
		}
		synchronized = true;
		if (observation.Raw >= first)
		{
			started = true;
			clock.MarkPlaying(pressed: true);
		}
		if (started && observation.Raw >= last)
		{
			reachedEnd = true;
		}
		if (context.Failed && !mods.HasFlag(Mods.NF))
		{
			return new ClockDecision(PlaybackPhase.Stopped, Rejoin: false, "health depleted without NF");
		}
		return clockDecision;
	}
}
