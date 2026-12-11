namespace Autosu.Core;

public sealed record DisplayLayout(ClientArea Client, DisplaySettings Settings, ViewportGeometry Viewport, string Source)
{
	public DisplayOutput? Output { get; set; }
}
