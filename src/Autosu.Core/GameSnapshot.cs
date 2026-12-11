namespace Autosu.Core;

public sealed record GameSnapshot(int State = -1, string Hash = "", Mods Mods = Mods.None, double Accuracy = 0.0, int N300 = 0, int N100 = 0, int N50 = 0, int Misses = 0, string K1 = "", string K2 = "", bool RawInput = true, double Sensitivity = -1.0, long Received = 0L, bool IsOnline = false, int LoginStatus = -1, int Mode = -1, bool Failed = false, bool? Paused = null, string GameFolder = "", string SongsFolder = "", double RenderWidth = 0.0, double RenderHeight = 0.0, bool Fullscreen = false, DisplaySettings? Display = null)
{
	public int? ProcessId { get; set; }

	public GameClientKind Client { get; set; }

	public LazerTelemetry? Lazer { get; set; }

	public string Title { get; set; } = "";


	public string Difficulty { get; set; } = "";


	public bool JudgementsAvailable { get; set; }

	public bool MouseSettingsAvailable { get; set; } = true;


	public bool? TabletEnabled { get; set; }

	public bool? TabletConnected { get; set; }

	public double? LiveTime { get; set; }
}
