namespace Autosu.Desktop;

internal sealed record RunningGame(int Id, string Path)
{
	public string Display => $"osu! · PID {Id}";
}
