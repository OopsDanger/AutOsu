using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Desktop;

internal sealed class NoticeCenter
{
	private readonly List<Notice> entries = new List<Notice>();

	private readonly Dictionary<string, double> recentlyShown = new Dictionary<string, double>();

	public IReadOnlyList<Notice> Items => entries;

	public bool Add(string title, string detail, NoticeKind kind, double nowMs)
	{
		string key = $"{kind}|{title}|{detail}";
		if (recentlyShown.TryGetValue(key, out var value) && nowMs - value < 2000.0)
		{
			return false;
		}
		string[] array = (from x in recentlyShown
			where nowMs - x.Value > 2000.0
			select x.Key).ToArray();
		foreach (string key2 in array)
		{
			recentlyShown.Remove(key2);
		}
		recentlyShown[key] = nowMs;
		entries.Insert(0, new Notice(Guid.NewGuid(), title, detail, kind, kind switch
		{
			NoticeKind.Warning => 5000, 
			NoticeKind.Error => 6000, 
			_ => 3000, 
		}));
		if (entries.Count > 3)
		{
			entries.RemoveAt(entries.Count - 1);
		}
		return true;
	}

	public bool Advance(double elapsedMs, bool foreground, bool hovered)
	{
		if (!foreground || hovered)
		{
			return false;
		}
		for (int i = 0; i < entries.Count; i++)
		{
			entries[i] = entries[i]with
			{
				RemainingMs = entries[i].RemainingMs - Math.Max(0.0, elapsedMs)
			};
		}
		return entries.RemoveAll((Notice x) => x.RemainingMs <= 0.0) > 0;
	}

	public void Dismiss(Guid id)
	{
		entries.RemoveAll((Notice x) => x.Id == id);
	}
}
