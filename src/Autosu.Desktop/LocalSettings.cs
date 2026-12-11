using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record LocalSettings(string OsuExecutable = "", string Songs = "", int Port = 24050, bool RequireOffline = true, bool DetailedDiagnostics = false, ViewportCalibration? Calibration = null, bool CalibrationEnabled = false, bool UiAnimations = true, int PrecisePollRateMs = 4)
{
	public OverlayOptions Overlay { get; set; } = new OverlayOptions();


	public GameClientKind Client { get; set; } = GameClientKind.Stable;

}
