using System;
using System.Diagnostics;

namespace Autosu.Core;

public sealed class SongClock
{
	private readonly object gate = new object();

	private double songTime;

	private double estimate;

	private double correction;

	private long received;

	private long advanced;

	private long estimateAt;

	private long sequence;

	private long epoch;

	private GameSnapshot context = new GameSnapshot(-1, "", Mods.None, 0.0, 0, 0, 0, 0, "", "", RawInput: true, -1.0, 0L);

	private string source = "unavailable";

	private string resetReason = "initial";

	public double Rate { get; set; } = 1.0;


	public double SampleAgeMs
	{
		get
		{
			lock (gate)
			{
				return (received == 0L) ? double.PositiveInfinity : Stopwatch.GetElapsedTime(received).TotalMilliseconds;
			}
		}
	}

	public double AdvanceAgeMs
	{
		get
		{
			lock (gate)
			{
				return (advanced == 0L) ? double.PositiveInfinity : Stopwatch.GetElapsedTime(advanced).TotalMilliseconds;
			}
		}
	}

	public double Now
	{
		get
		{
			lock (gate)
			{
				Advance(Stopwatch.GetTimestamp());
				return estimate;
			}
		}
	}

	public ClockObservation Observe()
	{
		lock (gate)
		{
			Advance(Stopwatch.GetTimestamp());
			return new ClockObservation(sequence, epoch, songTime, estimate, received, advanced, context, source, resetReason);
		}
	}

	private void Advance(long now)
	{
		if (estimateAt == 0L)
		{
			estimateAt = now;
			return;
		}
		long val = advanced + (long)((double)Stopwatch.Frequency * 0.09);
		long num = Math.Min(now, val);
		if (num > estimateAt)
		{
			estimate += (double)(num - estimateAt) * 1000.0 / (double)Stopwatch.Frequency * Rate * (1.0 + correction);
		}
		estimateAt = now;
	}

	public void Update(double time, GameSnapshot? state = null, string clockSource = "synthetic")
	{
		lock (gate)
		{
			if (double.IsFinite(time))
			{
				long timestamp = Stopwatch.GetTimestamp();
				Advance(timestamp);
				bool flag = advanced != 0L && Stopwatch.GetElapsedTime(advanced).TotalMilliseconds > 90.0 && time != songTime;
				bool flag2 = (object)state != null && (context.State != state.State || context.Hash != state.Hash || context.Mods != state.Mods);
				if (flag2)
				{
					epoch++;
				}
				double num = ((received == 0L) ? 0.0 : ((double)(timestamp - received) * 1000.0 / (double)Stopwatch.Frequency));
				resetReason = ((received == 0L) ? "initial" : (flag2 ? "context" : (flag ? "resume" : ((time < songTime - 20.0) ? "raw-backward" : ((time - songTime > num * Rate + 100.0) ? "raw-forward" : "none")))));
				bool num2 = resetReason != "none";
				if ((object)state != null)
				{
					context = state;
				}
				source = clockSource;
				sequence++;
				if (num2)
				{
					estimate = time;
					estimateAt = timestamp;
					correction = 0.0;
				}
				else if (time != songTime)
				{
					correction = Math.Clamp((time - estimate) / 250.0, -0.05, 0.05);
				}
				if (received == 0L || time != songTime)
				{
					advanced = timestamp;
				}
				songTime = time;
				received = timestamp;
			}
		}
	}
}
