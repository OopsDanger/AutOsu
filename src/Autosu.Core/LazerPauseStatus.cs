namespace Autosu.Core;

public sealed record LazerPauseStatus(int Schema, long ReadAt, bool? Pending, bool? Visible, string Status)
{
	public bool Fresh(long now)
	{
		if (Schema == 1 && ReadAt > 0 && now >= ReadAt && now - ReadAt <= 250 && Pending.HasValue && Visible.HasValue)
		{
			if ((!(Status == "not-resuming") || Pending != false || Visible != false) && (!(Status == "pause-menu") || Pending != false || !Visible.GetValueOrDefault()))
			{
				if (Status == "resume-target-ready" && Pending.GetValueOrDefault())
				{
					return Visible == false;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public static ClockObservation ForClock(ClockObservation o, long now)
	{
		GameSnapshot context = o.Context;
		if ((object)context != null && context.Client == GameClientKind.Lazer && context.State == 2)
		{
			LazerTelemetry lazer = context.Lazer;
			if ((object)lazer != null && lazer.Version == "2026.1117.0" && (lazer.PlayerActive ?? false))
			{
				LazerPauseStatus pauseStatus = lazer.PauseStatus;
				if ((object)pauseStatus != null && pauseStatus.Fresh(now))
				{
					return o with
					{
						Context = context with
						{
							Paused = (pauseStatus.Visible.GetValueOrDefault() || pauseStatus.Pending.GetValueOrDefault())
						}
					};
				}
			}
		}
		return o;
	}
}
