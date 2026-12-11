using System;

namespace Autosu.Desktop;

internal sealed record PreparationEvent(PreparationStage Stage, string Message, DateTimeOffset At)
{
	public string StageName => Stage.ToString();

	public int? GameState { get; set; }

	public int? LoginStatus { get; set; }

	public bool? Connected { get; set; }

	public double? StateAgeMs { get; set; }

	public double? ClockAgeMs { get; set; }

	public string? ClockSource { get; set; }
}
