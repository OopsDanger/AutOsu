using System;
using System.IO;
using System.Linq;

namespace Autosu.Desktop;

internal static class DetectionPolicy
{
	public static bool SameDirectory(string? a, string? b)
	{
		if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
		{
			return false;
		}
		try
		{
			return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
		}
		catch (ArgumentException)
		{
			return false;
		}
	}

	public static RunningGame? Choose(RunningGame[] games, string apiFolder, int? foreground, int? previous)
	{
		string apiFolder2 = apiFolder;
		if (games.Length == 1)
		{
			return games[0];
		}
		RunningGame[] array = games.Where((RunningGame g) => SameDirectory(Path.GetDirectoryName(g.Path), apiFolder2)).ToArray();
		if (array.Length == 1)
		{
			return array[0];
		}
		return games.FirstOrDefault((RunningGame g) => g.Id == foreground) ?? games.FirstOrDefault((RunningGame g) => g.Id == previous);
	}

	public static string? Songs(RunningGame game, string apiGame, string apiSongs, Func<string, bool> exists)
	{
		if (SameDirectory(Path.GetDirectoryName(game.Path), apiGame) && !string.IsNullOrWhiteSpace(apiSongs) && exists(apiSongs))
		{
			return Path.GetFullPath(apiSongs);
		}
		string text = Path.Combine(Path.GetDirectoryName(game.Path), "Songs");
		if (!exists(text))
		{
			return null;
		}
		return text;
	}
}
