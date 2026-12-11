namespace Autosu.Desktop;

internal sealed record OverlayView(string Title, string Mode, bool Stale, string? Footer = null, OverlayTone Tone = OverlayTone.Neutral);
