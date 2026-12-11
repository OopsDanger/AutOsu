namespace Autosu.Core;

public sealed record LazerNavigation(int Schema, long ReadAt, bool? ModsVisible, bool? SearchFocused)
{
	public bool Fresh(long now)
	{
		if (Schema == 1 && ReadAt > 0 && now >= ReadAt && now - ReadAt <= 750 && ModsVisible.HasValue)
		{
			return SearchFocused.HasValue;
		}
		return false;
	}
}
