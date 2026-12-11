namespace Autosu.Desktop;

internal sealed record PlaybackKeyLog(int ObjectIndex, int Side, bool Down, double PlannedSongTime, double RawSongTime, double SampleSongTime, double WallElapsedMs, string ClockSource, string Reason);
