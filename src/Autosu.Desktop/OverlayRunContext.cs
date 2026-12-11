using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record OverlayRunContext(Guid Id, string Hash, Mods Mods, ControlMode Control, AimMode Mode, double? Target, double? Estimate, long StartedAt)
{
	public PlaybackPhase? Phase { get; set; }
}
