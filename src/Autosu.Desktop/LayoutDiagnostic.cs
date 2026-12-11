using System;
using System.Diagnostics;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record LayoutDiagnostic(long AtUnixMs, bool ServiceConnected, int GameState, double? StateAgeMs, double? LayoutAgeMs, DisplaySettings? Settings, WindowDisplayObservation? Window, ViewportGeometry? Viewport = null, string? Source = null, string Phase = "layout-read")
{
	public static LayoutDiagnostic Capture(TosuClient client, WindowDisplayObservation? window, string phase)
	{
		GameSnapshot snapshot = client.Snapshot;
		long num = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		bool connected = client.Connected;
		int state = snapshot.State;
		double? stateAgeMs = ((snapshot.Received == 0L) ? null : new double?(Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds));
		long? num2 = snapshot.Display?.ReadAt;
		return new LayoutDiagnostic(num, connected, state, stateAgeMs, (num2.HasValue && num2.GetValueOrDefault() > 0) ? new double?(num - snapshot.Display.ReadAt) : null, snapshot.Display, window, null, null, phase);
	}
}
