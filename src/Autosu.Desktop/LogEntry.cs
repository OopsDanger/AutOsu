using System;

namespace Autosu.Desktop;

internal sealed record LogEntry(DateTimeOffset At, string Level, string Stage, string Message, object? Data = null, string? FaultId = null);
