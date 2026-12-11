using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class NavigationInput
{
	[CompilerGenerated]
	private nint _003Cwindow_003EP;

	[CompilerGenerated]
	private ImeSession _003Cime_003EP;

	[CompilerGenerated]
	private Action<string>? _003Creport_003EP;

	private readonly INavigationKeyboard keyboard;

	private readonly Func<int, CancellationToken, Task> delay;

	public NavigationInput(nint window, ImeSession ime, INavigationKeyboard? keyboard = null, Func<int, CancellationToken, Task>? delay = null, Action<string>? report = null)
	{
		_003Cwindow_003EP = window;
		_003Cime_003EP = ime;
		_003Creport_003EP = report;
		this.keyboard = keyboard ?? new NativeNavigationKeyboard();
		this.delay = delay ?? new Func<int, CancellationToken, Task>(Task.Delay);
	}

	private void Guard(CancellationToken ct)
	{
		ct.ThrowIfCancellationRequested();
		if (keyboard.IsHeld(123))
		{
			throw new OperationCanceledException("F12 emergency stop before navigation", ct);
		}
		if (!keyboard.Focused(_003Cwindow_003EP))
		{
			throw new InputFocusLostException("osu! 已失去焦点，未发送后续菜单输入。");
		}
	}

	public async Task Prepare(CancellationToken ct)
	{
		Guard(ct);
		int prior = _003Cime_003EP.CloseCount;
		await _003Cime_003EP.EnsureNavigationClosedAsync(ct);
		Guard(ct);
		if (_003Cime_003EP.CloseCount > prior)
		{
			_003Creport_003EP?.Invoke("已临时关闭并回读确认游戏组合输入，继续菜单操作。");
		}
	}

	public async Task Tap(ushort key, CancellationToken ct)
	{
		await Prepare(ct);
		nint layout = keyboard.Layout(_003Cwindow_003EP);
		if (keyboard.IsHeld(key))
		{
			throw new InvalidOperationException($"菜单键 {key} 正被用户按住，请释放后重新运行；未接管该按键。");
		}
		keyboard.Key(key, down: true, layout);
		try
		{
			await delay(35, ct);
		}
		finally
		{
			keyboard.Key(key, down: false, layout);
		}
		await delay(45, ct);
	}

	public async Task Chord(ushort modifier, ushort key, CancellationToken ct)
	{
		await Prepare(ct);
		nint layout = keyboard.Layout(_003Cwindow_003EP);
		if (keyboard.IsHeld(modifier))
		{
			throw new InvalidOperationException("请释放用户按住的修饰键后重新运行。");
		}
		keyboard.Key(modifier, down: true, layout);
		try
		{
			await Tap(key, ct);
		}
		finally
		{
			keyboard.Key(modifier, down: false, layout);
		}
	}

	public async Task ClearSearch(int words, CancellationToken ct)
	{
		await Prepare(ct);
		nint layout = keyboard.Layout(_003Cwindow_003EP);
		if (keyboard.IsHeld(17))
		{
			throw new InvalidOperationException("请释放用户按住的 Ctrl 后重新运行。");
		}
		keyboard.Key(17, down: true, layout);
		try
		{
			for (int i = 0; i < words; i++)
			{
				await Tap(8, ct);
			}
		}
		finally
		{
			keyboard.Key(17, down: false, layout);
		}
	}

	public async Task Type(string text, CancellationToken ct)
	{
		foreach (char c in text)
		{
			await Prepare(ct);
			keyboard.Unicode(c, down: true);
			keyboard.Unicode(c, down: false);
		}
	}

	public async Task ApplyLazerMods(Mods mods, Func<GameSnapshot> observe, CancellationToken ct)
	{
		Func<GameSnapshot> observe2 = observe;
		mods = ClientRules.EffectiveMods(mods, GameClientKind.Lazer);
		GameSnapshot initial = observe2();
		string hash = initial.Hash;
		GameSnapshot first = Current();
		if (!Visible(first))
		{
			long at2 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			await Tap(112, ct);
			await WaitFor(Visible, at2);
		}
		await WaitFor(Visible, first.Lazer.Navigation.ReadAt, settleFocus: true);
		if (Focused(Current()))
		{
			await Chord(17, 65, ct);
			await Tap(8, ct);
			long at2 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			await Tap(9, ct);
			await WaitFor((GameSnapshot s) => Visible(s) && !Focused(s), at2);
		}
		long clearedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		await Tap(8, ct);
		await WaitFor((GameSnapshot s) => Visible(s) && !Focused(s) && s.Mods == Mods.None, clearedAt);
		long focusedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		await Tap(9, ct);
		await WaitFor((GameSnapshot s) => Visible(s) && Focused(s), focusedAt);
		Mods applied = Mods.None;
		string[] array = ClientModState.LazerAcronyms(mods);
		foreach (string acronym in array)
		{
			if (!Visible(Current()) || !Focused(Current()))
			{
				throw new InvalidOperationException("Mods 搜索未聚焦；未输入或开局。");
			}
			await Type(acronym, ct);
			await delay(150, ct);
			if (!Visible(Current()) || !Focused(Current()))
			{
				throw new InvalidOperationException("Mods 面板已离开；未发送 Enter。");
			}
			applied = ModRules.Normalize(applied | ModSelection.Parse((acronym == "CN") ? "CM" : acronym));
			long at2 = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			await Tap(13, ct);
			await WaitFor((GameSnapshot s) => Visible(s) && Focused(s) && s.Mods == applied, at2);
			await Chord(17, 65, ct);
			await Tap(8, ct);
		}
		long closedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		await Tap(112, ct);
		await WaitFor((GameSnapshot s) => !Visible(s) && !Focused(s) && s.Mods == mods, closedAt);
		GameSnapshot Current(bool requireNavigation = true)
		{
			Guard(ct);
			GameSnapshot gameSnapshot2 = observe2();
			if (gameSnapshot2.Client == GameClientKind.Lazer && gameSnapshot2.ProcessId == initial.ProcessId && gameSnapshot2.State == 5 && !(gameSnapshot2.Hash != hash) && !(gameSnapshot2.Lazer?.Version != "2026.1117.0") && gameSnapshot2.Received != 0L && !(Stopwatch.GetElapsedTime(gameSnapshot2.Received).TotalMilliseconds > 1000.0) && gameSnapshot2.Lazer.SupportedMods)
			{
				if (requireNavigation)
				{
					LazerNavigation? navigation2 = gameSnapshot2.Lazer.Navigation;
					if ((object)navigation2 == null || !navigation2.Fresh(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
					{
						goto IL_00ff;
					}
				}
				return gameSnapshot2;
			}
			goto IL_00ff;
			IL_00ff:
			throw new InvalidOperationException("lazer Mods 面板、焦点或谱面身份未确认；未发送后续菜单输入。");
		}
		static bool Focused(GameSnapshot s)
		{
			return s.Lazer.Navigation.SearchFocused.GetValueOrDefault();
		}
		static bool Visible(GameSnapshot s)
		{
			return s.Lazer.Navigation.ModsVisible.GetValueOrDefault();
		}
		async Task WaitFor(Func<GameSnapshot, bool> ready, long after, bool settleFocus = false)
		{
			Stopwatch watch = Stopwatch.StartNew();
			bool? previousFocus = null;
			long firstStable = 0L;
			long lastStable = 0L;
			int samples = 0;
			while (true)
			{
				GameSnapshot gameSnapshot = Current(requireNavigation: false);
				LazerNavigation navigation = gameSnapshot.Lazer.Navigation;
				if ((object)navigation != null && navigation.Fresh(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) && navigation.ReadAt >= after && ready(gameSnapshot))
				{
					if (!settleFocus)
					{
						return;
					}
					if (previousFocus != navigation.SearchFocused)
					{
						previousFocus = navigation.SearchFocused;
						firstStable = navigation.ReadAt;
						lastStable = 0L;
						samples = 0;
					}
					if (lastStable != navigation.ReadAt)
					{
						samples++;
						lastStable = navigation.ReadAt;
					}
					if (samples >= 3 && navigation.ReadAt - firstStable >= 200)
					{
						return;
					}
				}
				else
				{
					previousFocus = null;
					samples = 0;
					long num;
					lastStable = (num = 0L);
					firstStable = num;
				}
				if (watch.ElapsedMilliseconds > 2500)
				{
					break;
				}
				await delay(25, ct);
			}
			throw new TimeoutException("lazer Mods 面板未确认操作结果，已停止；未开局。");
		}
	}

	public async Task ApplyMods(Mods mods, CancellationToken ct)
	{
		mods = ModRules.Normalize(mods);
		await Tap(112, ct);
		await delay(200, ct);
		await Tap(49, ct);
		(Mods, ushort, int)[] array = new(Mods, ushort, int)[16]
		{
			(Mods.EZ, 81, 1),
			(Mods.NF, 87, 1),
			(Mods.HT, 69, 1),
			(Mods.HR, 65, 1),
			(Mods.PF, 83, 2),
			(Mods.SD, 83, 1),
			(Mods.NC, 68, 2),
			(Mods.DT, 68, 1),
			(Mods.HD, 70, 1),
			(Mods.FL, 71, 1),
			(Mods.SO, 67, 1),
			(Mods.ScoreV2, 66, 1),
			(Mods.AP, 88, 1),
			(Mods.RX, 90, 1),
			(Mods.CM, 86, 2),
			(Mods.AT, 86, 1)
		};
		(Mods Mod, ushort Key, int Count)[] array2 = array;
		for (int j = 0; j < array2.Length; j++)
		{
			(Mods Mod, ushort Key, int Count) binding = array2[j];
			if (mods.HasFlag(binding.Mod) && (binding.Mod != Mods.SD || !mods.HasFlag(Mods.PF)) && (binding.Mod != Mods.DT || !mods.HasFlag(Mods.NC)) && (binding.Mod != Mods.AT || !mods.HasFlag(Mods.CM)))
			{
				for (int i = 0; i < binding.Count; i++)
				{
					await Tap(binding.Key, ct);
				}
			}
		}
		await Tap(50, ct);
		await delay(250, ct);
	}
}
