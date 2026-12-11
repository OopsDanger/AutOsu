using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class LazerRunGate
{
	[CompilerGenerated]
	private string _003Chash_003EP;

	[CompilerGenerated]
	private string _003Cversion_003EP;

	[CompilerGenerated]
	private double _003CfirstObject_003EP;

	[CompilerGenerated]
	private double _003Cend_003EP;

	[CompilerGenerated]
	private long _003CarmedSequence_003EP;

	[CompilerGenerated]
	private Mods _003CexpectedMods_003EP;

	private bool started;

	private bool finished;

	private double lastPlay;

	private double? resultBegan;

	private readonly PlaybackClockGate clock;

	public bool Started => started;

	public LazerRunGate(string hash, string version, double firstObject, double end, long armedSequence, Mods expectedMods = Mods.NF)
	{
		_003Chash_003EP = hash;
		_003Cversion_003EP = version;
		_003CfirstObject_003EP = firstObject;
		_003Cend_003EP = end;
		_003CarmedSequence_003EP = armedSequence;
		_003CexpectedMods_003EP = expectedMods;
		lastPlay = double.NegativeInfinity;
		clock = new PlaybackClockGate(_003Chash_003EP, _003CexpectedMods_003EP, _003CfirstObject_003EP, _003CarmedSequence_003EP);
	}

	public void MarkPressed()
	{
		clock.MarkPlaying(pressed: true);
	}

	public ClockDecision Step(ClockObservation o, double wallMs, double sampleAge, double advanceAge, double frequency)
	{
		if (finished)
		{
			return new ClockDecision(PlaybackPhase.Finished, Rejoin: false, "lazer result complete");
		}
		if (sampleAge > 250.0)
		{
			throw new InvalidOperationException("Lazer state/clock stale.");
		}
		if (o.Context.State == 7)
		{
			if (!started || lastPlay < _003Cend_003EP - 250.0)
			{
				throw new InvalidOperationException("Premature or unrelated results.");
			}
			GameSnapshot context = o.Context;
			if (context.Client != GameClientKind.Lazer || context.Lazer?.Version != _003Cversion_003EP || !context.Hash.Equals(_003Chash_003EP, StringComparison.OrdinalIgnoreCase))
			{
				LazerReadiness.RequireSameIdentity(context, _003Chash_003EP, _003Cversion_003EP, _003CexpectedMods_003EP);
			}
			double valueOrDefault = resultBegan.GetValueOrDefault();
			if (!resultBegan.HasValue)
			{
				valueOrDefault = wallMs;
				resultBegan = valueOrDefault;
			}
			if (wallMs - resultBegan > 3000.0)
			{
				throw new InvalidOperationException("Current result identity did not become ready.");
			}
			if (_003CexpectedMods_003EP != 0)
			{
				LazerTelemetry lazer = context.Lazer;
				if ((object)lazer != null)
				{
					int? modBits = lazer.ModBits;
					if (modBits.HasValue && modBits.GetValueOrDefault() == 0 && lazer.ModsArrayKnown && lazer.SupportedMods)
					{
						double? rate = lazer.Rate;
						if (rate.HasValue && rate.GetValueOrDefault() == 1.0)
						{
							return new ClockDecision(PlaybackPhase.WaitingResult, Rejoin: false, "loading current result metadata; no input");
						}
					}
				}
			}
		}
		else
		{
			double? rate = resultBegan;
			if (rate.HasValue)
			{
				throw new InvalidOperationException("Left results before current identity was verified.");
			}
		}
		LazerReadiness.RequireSameIdentity(o.Context, _003Chash_003EP, _003Cversion_003EP, _003CexpectedMods_003EP);
		if (!started)
		{
			if (o.Context.State == 5)
			{
				return new ClockDecision(PlaybackPhase.WaitingClock, Rejoin: false, "awaiting manual start");
			}
			if (o.Context.State != 2 || o.Sequence <= _003CarmedSequence_003EP || o.Raw > _003CfirstObject_003EP)
			{
				throw new InvalidOperationException("Not a fresh manually started run.");
			}
			started = true;
		}
		if (o.Context.State == 2 && lastPlay > double.NegativeInfinity && o.Raw < lastPlay - 20.0)
		{
			throw new InvalidOperationException("Lazer retry or backwards clock reset ends this attempt.");
		}
		if (o.Context.State == 7)
		{
			if (lastPlay < _003Cend_003EP - 250.0)
			{
				throw new InvalidOperationException("Premature or unrelated results.");
			}
		}
		else if (o.Context.State != 2)
		{
			throw new InvalidOperationException("Exited current run.");
		}
		ClockDecision clockDecision = clock.Step(o, wallMs, sampleAge, advanceAge, frequency);
		if (clockDecision.Phase == PlaybackPhase.Stopped)
		{
			throw new InvalidOperationException(ClockStopText.Describe(clockDecision.Reason, "Lazer clock protection: "));
		}
		if (o.Context.State == 2)
		{
			lastPlay = Math.Max(lastPlay, o.Raw);
		}
		if (clockDecision.Phase == PlaybackPhase.Finished)
		{
			finished = true;
		}
		return clockDecision;
	}
}
