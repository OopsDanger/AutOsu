using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class QueueRunner
{
	private MouseSession? mouseOnly;

	private KeyboardSession? keyboardOnly;

	private long layoutReceivedAfter;

	private long layoutSettingsAfter;

	private LayoutDiagnostic? lastLayoutDiagnostic;

	private readonly TosuClient client;

	private GameClientKind? frozenClient;

	private InputSession? input;

	private CursorOwnership? cursorOwnership;

	private PlaybackLoopBudget? playbackLoop;

	private OwnedKeyPulse? introPulse;

	private readonly List<OpeningDiagnostic> openingDiagnostics = new List<OpeningDiagnostic>();

	private KeysOnlyAccuracySummary? keysOnlyAccuracySummary;

	private KeysOnlyJitterSummary? keysOnlyJitterSummary;

	private long diagnosticBytes;

	private bool diagnosticsTruncated;

	private int introSkips;

	public volatile bool PauseBetweenItems;

	private NavigationInput? navigation;

	private ImeSession? navigationIme;

	private Playfield? preparedField;

	private readonly List<PreparationEvent> preparation = new List<PreparationEvent>();

	private readonly List<PlaybackKeyLog> inputTiming = new List<PlaybackKeyLog>();

	private readonly List<SkippedKey> skipped = new List<SkippedKey>();

	private readonly Queue<ClockTrace> clockTrace = new Queue<ClockTrace>();

	private readonly List<ClockTrace> clockTransitions = new List<ClockTrace>();

	private readonly List<CursorTelemetry> cursorTrace = new List<CursorTelemetry>();

	private readonly List<EntryDiagnostic> entries = new List<EntryDiagnostic>();

	private int omittedSkippedKeys;

	private long sentPresses;

	private long sentReleases;

	private int? lastDispatchedObject;

	private long mouseSends;

	private long startSequence;

	private Vec? firstMouse;

	private Vec? lastMouse;

	internal volatile PlaybackPhase OverlayPhase;

	private string environmentKey = "";

	private double lead;

	private Exception? reportedReleaseFailure;

	public OpeningOptions Opening { get; set; } = new OpeningOptions();


	public AccuracyPolicy AccuracyPolicy { get; set; } = new AccuracyPolicy();


	public ViewportCalibration? Calibration { get; set; }

	public bool RequireOffline { get; set; } = true;


	public int? GameProcessId { get; set; }

	public bool DetailedDiagnostics { get; set; }

	public Exception? ReleaseFailure { get; private set; }

	public event Action? CalibrationInvalidated;

	public event Action<OverlayRunContext?>? OverlayRunChanged;

	public event Action<int, PlayPlan>? Planned;

	public event Action<int, AimOnlyPlan>? AimPlanned;

	public event Action<int, KeysOnlyPlan>? KeysPlanned;

	public event Action<int, Mods>? Monitoring;

	public event Action<PreparationStage, string>? PreparationChanged;

	public event Action<string>? Status;

	public event Action<string>? Warning;

	public event Action<int, RunResult>? Finished;

	private async Task<RunResult> PlayAimOnly(AimOnlyPlan plan, QueueRequest item, nint window, CancellationToken ct)
	{
		AimOnlyPlan plan2 = plan;
		Playfield field = preparedField ?? throw new IOException("仅瞄准视口尚未确认。");
		if (!field.SameLayout(ReadLayout(window)))
		{
			throw new IOException("开局布局已变化，请重新运行。");
		}
		NativeKeyboardLayouts layouts = new NativeKeyboardLayouts();
		KeyboardLayoutInfo layout = layouts.Read(window);
		if (layout.Handle == 0)
		{
			throw new IOException("开局键盘布局未确认。");
		}
		Stopwatch watch = Stopwatch.StartNew();
		double nextLayout = 0.0;
		bool escapeDown = false;
		PlaybackPhase? phase = null;
		long clockSequence = 0L;
		MouseSession mouse = new MouseSession(new NativeMouseSink());
		try
		{
			cursorOwnership = mouse.Ownership;
			Volatile.Write(ref mouseOnly, mouse);
			ViewportGeometry v = field.Geometry;
			Native.timeBeginPeriod(1u);
			try
			{
				await Task.Run(() => AimOnlyPlayback.Run(plan2, startSequence, Opening, delegate
				{
					GameSnapshot snapshot = client.Snapshot;
					ClockObservation clockObservation = LazerPauseStatus.ForClock(client.Clock.Observe(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
					double totalMilliseconds = Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds;
					int state = snapshot.State;
					bool flag = ((state == 5 || state == 7) ? true : false);
					bool flag2 = flag;
					if (flag2)
					{
						clockObservation = clockObservation with
						{
							Context = snapshot
						};
					}
					bool flag3 = (Native.GetAsyncKeyState(27) & 0x8000) != 0;
					bool exitKey = flag3 && !escapeDown;
					escapeDown = flag3;
					bool retryKey = ((uint)Native.GetAsyncKeyState(17) & 0x8000u) != 0 && (Native.GetAsyncKeyState(82) & 0x8000) != 0;
					return new PassiveFrame(clockObservation, watch.Elapsed.TotalMilliseconds, flag2 ? totalMilliseconds : client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency, client.Connected, totalMilliseconds, exitKey, retryKey);
				}, delegate
				{
					Focus(window);
					CheckSession(client.Snapshot);
					InputGuard.Heartbeat();
					if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
					{
						throw new OperationCanceledException("F12 emergency stop", ct);
					}
					if (watch.Elapsed.TotalMilliseconds >= nextLayout)
					{
						if (plan2.Map.Client == GameClientKind.Lazer && client.Clock.Now >= plan2.Map.Duration)
						{
							RequireLazerWindow(field, window);
						}
						else if (!field.SameLayout(ReadLayout(window)))
						{
							throw new IOException("游戏窗口、DPI 或布局已变化，仅瞄准停止。");
						}
						NativeKeyboardLayouts.RequireUnchanged(layouts, window, layout);
						ImeSession.RequireClosed(window);
						nextLayout = watch.Elapsed.TotalMilliseconds + 50.0;
					}
				}, () => field.ToOsu(Native.ActualCursor()), field.ToScreen, field.ToOsu(new Vec(v.X, v.Y)), field.ToOsu(new Vec(v.X + v.Width, v.Y + v.Height)), mouse, new NativeInputSink(layout.Handle), () => (Native.GetAsyncKeyState(32) & 0x8000) != 0, delegate(OpeningDiagnostic d)
				{
					openingDiagnostics.Add(d);
					if (d.Event == "skip-observed")
					{
						introSkips++;
					}
				}, delegate(EntryDiagnostic e)
				{
					Record(entries, e);
					if (e.AffectedObjects.Count > 0)
					{
						openingDiagnostics.Add(new OpeningDiagnostic("entry-limited", e.Start, "affected objects: " + string.Join(",", e.AffectedObjects)));
						this.Status?.Invoke("仅瞄准接入受限，详见运动诊断。");
					}
				}, delegate(Vec screen)
				{
					mouseSends++;
					Vec valueOrDefault = firstMouse.GetValueOrDefault();
					if (!firstMouse.HasValue)
					{
						valueOrDefault = screen;
						firstMouse = valueOrDefault;
					}
					lastMouse = screen;
				}, delegate(ClockDecision d, ClockObservation o)
				{
					OverlayPhase = d.Phase;
					ClockTrace clockTrace = new ClockTrace(watch.Elapsed.TotalMilliseconds, o, d.Phase.ToString(), d.Reason);
					if (clockSequence != o.Sequence || d.Phase == PlaybackPhase.Stopped)
					{
						clockSequence = o.Sequence;
						this.clockTrace.Enqueue(clockTrace);
						while (this.clockTrace.Count > 512 || (this.clockTrace.Count > 0 && this.clockTrace.Peek().WallMs < clockTrace.WallMs - 10000.0))
						{
							this.clockTrace.Dequeue();
						}
					}
					if (phase != d.Phase || d.Rejoin)
					{
						phase = d.Phase;
						AppLog.Info("aim-only-playback", d.Reason, new
						{
							Control = ControlMode.AimOnly,
							Mode = AimMode.Human,
							Phase = d.Phase.ToString(),
							Raw = o.Raw,
							Estimated = o.Estimated,
							Source = o.Source
						});
						Record(clockTransitions, clockTrace);
					}
				}, ct, null, delegate(OwnedKeyPulse? p)
				{
					Volatile.Write(ref introPulse, p);
				}), ct);
				Exception releaseFailure = ReleaseFailure;
				if (releaseFailure != null)
				{
					throw new IOException("辅助按键释放未确认，队列停止。", releaseFailure);
				}
				if (sentPresses != 0L || sentReleases != 0L)
				{
					throw new IOException("仅瞄准击打输入不变量异常，已停止队列。");
				}
				GameSnapshot gameSnapshot = await ReadPassiveScore(plan2.Map, item.Mods, window, ct);
				return new RunResult(plan2.Map.Display, plan2.Map.Hash, "仅瞄准练习完成", item.TargetAccuracy, null, gameSnapshot?.Accuracy, gameSnapshot?.Misses, DateTimeOffset.Now)
				{
					Client = item.Client,
					ClientVersion = gameSnapshot?.Lazer?.Version,
					ActualComponents = gameSnapshot?.Lazer?.Components,
					Control = ControlMode.AimOnly,
					Completion = RunCompletion.AimOnlyFinished,
					Mode = AimMode.Human,
					Mods = item.Mods,
					ActualN300 = gameSnapshot?.N300,
					ActualN100 = gameSnapshot?.N100,
					ActualN50 = gameSnapshot?.N50,
					ObservedResultMods = (int?)gameSnapshot?.Mods,
					ExpectedObjects = plan2.Map.Objects.Count
				};
			}
			finally
			{
				mouse.Stop();
				Volatile.Write(ref mouseOnly, null);
				Native.timeEndPeriod(1u);
			}
		}
		finally
		{
			if (mouse != null)
			{
				((IDisposable)mouse).Dispose();
			}
		}
	}

	private async Task<RunResult> PlayKeysOnly(KeysOnlyPlan plan, QueueRequest item, nint window, CancellationToken ct)
	{
		KeysOnlyPlan plan2 = plan;
		Playfield field = preparedField ?? throw new IOException("仅按键视口尚未确认。");
		if (!field.SameLayout(ReadLayout(window)))
		{
			throw new IOException("开局布局已变化，请重新运行。");
		}
		NativeKeyboardLayouts layouts = new NativeKeyboardLayouts();
		KeyboardLayoutInfo layout = layouts.Read(window);
		if (layout.Handle == 0)
		{
			throw new IOException("开局键盘布局未确认。");
		}
		GameSnapshot snapshot = client.Snapshot;
		NativeKeyboardSink sink = new NativeKeyboardSink(layout.Handle);
		HitKeyResolution hitKeyResolution = HitKeys.Resolve(snapshot, item.CustomHitKeys, item.HitKeyFirst, item.HitKeySecond, item.HitKeyUsage);
		AppLog.Info("hit-keys", hitKeyResolution.Summary, new
		{
			HitKeyUsage = hitKeyResolution.Usage.ToString(),
			Custom = hitKeyResolution.Custom,
			SameKey = hitKeyResolution.SameKey
		});
		KeyboardSession session = new KeyboardSession(hitKeyResolution.First, hitKeyResolution.Second, sink, (ushort key) => (Native.GetAsyncKeyState(key) & 0x8000) != 0, plan2.KeyUsage);
		Volatile.Write(ref keyboardOnly, session);
		Stopwatch watch = Stopwatch.StartNew();
		double nextLayout = 0.0;
		bool escapeDown = false;
		PlaybackPhase? phase = null;
		long sequence = 0L;
		session.Released += delegate(int side)
		{
			sentReleases++;
			double now = client.Clock.Now;
			Record(inputTiming, new PlaybackKeyLog(-1, side, Down: false, now, now, now, watch.Elapsed.TotalMilliseconds, client.ClockSource, "owned-key release"));
		};
		Native.timeBeginPeriod(1u);
		try
		{
			await Task.Run(() => KeysOnlyPlayback.Run(plan2, startSequence, Opening, delegate
			{
				GameSnapshot snapshot2 = client.Snapshot;
				ClockObservation clockObservation = client.Clock.Observe();
				double totalMilliseconds = Stopwatch.GetElapsedTime(snapshot2.Received).TotalMilliseconds;
				int state = snapshot2.State;
				bool flag = ((state == 5 || state == 7) ? true : false);
				bool flag2 = flag;
				if (flag2)
				{
					clockObservation = clockObservation with
					{
						Context = snapshot2
					};
				}
				bool flag3 = (Native.GetAsyncKeyState(27) & 0x8000) != 0;
				bool exitKey = flag3 && !escapeDown;
				escapeDown = flag3;
				bool retryKey = ((uint)Native.GetAsyncKeyState(17) & 0x8000u) != 0 && (Native.GetAsyncKeyState(82) & 0x8000) != 0;
				return new PassiveFrame(clockObservation, watch.Elapsed.TotalMilliseconds, flag2 ? totalMilliseconds : client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency, client.Connected, totalMilliseconds, exitKey, retryKey);
			}, delegate
			{
				Focus(window);
				CheckSession(client.Snapshot);
				InputGuard.Heartbeat();
				if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
				{
					throw new OperationCanceledException("F12 emergency stop", ct);
				}
				if (watch.Elapsed.TotalMilliseconds >= nextLayout)
				{
					if (plan2.Map.Client == GameClientKind.Lazer && client.Clock.Now >= plan2.Map.Duration)
					{
						RequireLazerWindow(field, window);
					}
					else if (!field.SameLayout(ReadLayout(window)))
					{
						throw new IOException("游戏窗口、DPI 或布局已变化，仅按键已停止。");
					}
					NativeKeyboardLayouts.RequireUnchanged(layouts, window, layout);
					ImeSession.RequireClosed(window);
					nextLayout = watch.Elapsed.TotalMilliseconds + 50.0;
				}
			}, () => field.ToOsu(Native.ActualCursor()), session, sink, () => (Native.GetAsyncKeyState(32) & 0x8000) != 0, delegate(OpeningDiagnostic d)
			{
				openingDiagnostics.Add(d);
				if (d.Event == "skip-observed")
				{
					introSkips++;
				}
			}, delegate(KeyDispatch e)
			{
				TrackDispatch(e, client.Clock.Now, watch);
			}, delegate(SkippedKey s)
			{
				skipped.Add(s);
			}, delegate(ClockDecision d, ClockObservation o)
			{
				OverlayPhase = d.Phase;
				ClockTrace clockTrace = new ClockTrace(watch.Elapsed.TotalMilliseconds, o, d.Phase.ToString(), d.Reason);
				if (sequence != o.Sequence || d.Phase == PlaybackPhase.Stopped)
				{
					sequence = o.Sequence;
					this.clockTrace.Enqueue(clockTrace);
					while (this.clockTrace.Count > 512 || (this.clockTrace.Count > 0 && this.clockTrace.Peek().WallMs < clockTrace.WallMs - 10000.0))
					{
						this.clockTrace.Dequeue();
					}
				}
				if (phase != d.Phase || d.Rejoin)
				{
					phase = d.Phase;
					AppLog.Info("keys-only-playback", d.Reason, new
					{
						Control = ControlMode.KeysOnly,
						Phase = d.Phase.ToString(),
						Raw = o.Raw,
						Estimated = o.Estimated,
						Source = o.Source
					});
					Record(clockTransitions, clockTrace);
				}
			}, ct, null, delegate(OwnedKeyPulse? p)
			{
				Volatile.Write(ref introPulse, p);
			}, delegate(KeysOnlyAccuracySummary s)
			{
				keysOnlyAccuracySummary = s;
			}, delegate(KeysOnlyJitterSummary s)
			{
				keysOnlyJitterSummary = s;
			}), ct);
			Exception releaseFailure = ReleaseFailure;
			if (releaseFailure != null)
			{
				throw new IOException("软件持键释放未确认，队列停止。", releaseFailure);
			}
			if (mouseSends != 0L)
			{
				throw new IOException("仅按键鼠标输入不变量异常，已停止队列。");
			}
			GameSnapshot gameSnapshot = await ReadPassiveScore(plan2.Map, item.Mods, window, ct);
			return new RunResult(plan2.Map.Display, plan2.Map.Hash, "仅按键练习完成", item.TargetAccuracy, null, gameSnapshot?.Accuracy, gameSnapshot?.Misses, DateTimeOffset.Now)
			{
				Client = item.Client,
				ClientVersion = gameSnapshot?.Lazer?.Version,
				ActualComponents = gameSnapshot?.Lazer?.Components,
				Control = ControlMode.KeysOnly,
				Completion = RunCompletion.KeysOnlyFinished,
				Mods = item.Mods,
				ActualN300 = gameSnapshot?.N300,
				ActualN100 = gameSnapshot?.N100,
				ActualN50 = gameSnapshot?.N50,
				ObservedResultMods = (int?)gameSnapshot?.Mods,
				ExpectedObjects = plan2.Map.Objects.Count
			};
		}
		finally
		{
			EmergencyRelease();
			Volatile.Write(ref keyboardOnly, null);
			Native.timeEndPeriod(1u);
		}
	}

	private async Task PrepareOpeningCursor(Beatmap map, QueueRequest item, HumanProfile profile, double visibleAt, nint window, CancellationToken ct)
	{
		Playfield field = preparedField ?? throw new IOException("开局视口未确认。");
		NativeKeyboardLayouts layouts = new NativeKeyboardLayouts();
		KeyboardLayoutInfo layout = layouts.Read(window);
		if (layout.Handle == 0)
		{
			throw new IOException("开局键盘布局未确认。");
		}
		using MouseSession mouse = new MouseSession(new NativeMouseSink());
		Volatile.Write(ref mouseOnly, mouse);
		Stopwatch watch = Stopwatch.StartNew();
		double nextLayout = 0.0;
		try
		{
			OpeningCursorResult openingCursorResult = await LazerOpeningPreparation.Run(map, item.Mods, (item.Mode == AimMode.Mechanical && item.Control == ControlMode.FullAutomation) ? null : profile, visibleAt, startSequence, delegate
			{
				ClockObservation clockObservation = client.Clock.Observe();
				return new OpeningCursorFrame(clockObservation, watch.Elapsed.TotalMilliseconds, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), client.Clock.SampleAgeMs, Stopwatch.GetElapsedTime(clockObservation.Context.Received).TotalMilliseconds, client.Connected);
			}, delegate
			{
				Focus(window);
				CheckSession(client.Snapshot);
				InputGuard.Heartbeat();
				if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
				{
					throw new OperationCanceledException("F12 during opening preparation", ct);
				}
				if (((uint)Native.GetAsyncKeyState(27) & 0x8000u) != 0)
				{
					throw new OperationCanceledException("Manual pause during opening preparation", ct);
				}
				if (watch.Elapsed.TotalMilliseconds >= nextLayout)
				{
					if (!field.SameLayout(ReadLayout(window)))
					{
						throw new IOException("开局准备期间游戏布局变化，已停止。");
					}
					NativeKeyboardLayouts.RequireUnchanged(layouts, window, layout);
					ImeSession.RequireClosed(window);
					nextLayout = watch.Elapsed.TotalMilliseconds + 20.0;
				}
			}, () => field.ToOsu(Native.ActualCursor()), field.ToScreen, mouse, delegate(Vec screen)
			{
				mouseSends++;
				Vec valueOrDefault = firstMouse.GetValueOrDefault();
				if (!firstMouse.HasValue)
				{
					valueOrDefault = screen;
					firstMouse = valueOrDefault;
				}
				lastMouse = screen;
			}, ct);
			openingDiagnostics.Add(new OpeningDiagnostic("loading-entry", openingCursorResult.Raw, $"used={openingCursorResult.Used}; completed={openingCursorResult.Completed}; duration={openingCursorResult.DurationMs:F1}; distance={openingCursorResult.Distance:F1}; {openingCursorResult.Reason}"));
			AppLog.Info("opening-entry", "Loading cursor preparation", openingCursorResult);
		}
		finally
		{
			mouse.Stop();
			Volatile.Write(ref mouseOnly, null);
		}
	}

	private async Task WaitLazerScene(Beatmap map, QueueRequest item, nint window, CancellationToken ct)
	{
		WindowDisplayObservation facts = WindowsDisplay.Observe(window);
		facts.RequireVisible();
		bool software = ExecutionPolicy.SoftwareInput(item.Mods);
		LazerSceneGate gate = new LazerSceneGate(map.Hash, client.Snapshot.Lazer.Version, map.Objects[0].Start, startSequence, facts.Client, item.Mods, software, requireHitKeys: true, item.Control, item.CustomHitKeys);
		Stopwatch watch = Stopwatch.StartNew();
		Queue<object> recent = new Queue<object>();
		long lastSequence = -1L;
		while (watch.ElapsedMilliseconds < 12000)
		{
			ct.ThrowIfCancellationRequested();
			Focus(window);
			InputGuard.Heartbeat();
			if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
			{
				throw new OperationCanceledException("F12 emergency stop", ct);
			}
			if (!client.Connected || client.Clock.SampleAgeMs > 250.0)
			{
				throw new IOException("lazer 状态读取中断，未发送游玩输入。");
			}
			if (WindowsDisplay.Observe(window).Client != facts.Client)
			{
				throw new IOException("lazer 开局期间窗口布局改变，未发送游玩输入。");
			}
			ClockObservation clockObservation = client.Clock.Observe();
			if (clockObservation.Sequence != lastSequence)
			{
				lastSequence = clockObservation.Sequence;
				GameSnapshot context = clockObservation.Context;
				recent.Enqueue(new
				{
					AtMs = watch.Elapsed.TotalMilliseconds,
					Raw = clockObservation.Raw,
					Sequence = clockObservation.Sequence,
					Paused = context.Paused,
					State = context.State,
					PlayerActive = context.Lazer?.PlayerActive,
					LayoutReady = context.Lazer?.LayoutReady,
					Scene = context.Lazer?.SceneStatus,
					Mods = context.Lazer?.ModBits
				});
				if (recent.Count > 16)
				{
					recent.Dequeue();
				}
			}
			GameSnapshot gameSnapshot;
			try
			{
				gameSnapshot = gate.Observe(clockObservation, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
			}
			catch (Exception ex)
			{
				ex.Data["LazerSceneStartup"] = recent.ToArray();
				try
				{
					AppLog.Info("lazer-scene-startup", "Input-free startup observations", new
					{
						FirstObject = map.Objects[0].Start,
						Recent = recent.ToArray()
					});
				}
				catch
				{
				}
				throw;
			}
			if ((object)gameSnapshot != null)
			{
				if (software)
				{
					await WaitStableLayout(window, ct);
				}
				return;
			}
			await Task.Delay(20, ct);
		}
		throw new IOException("lazer 实际场地或击打键未在开局前就绪，未发送游玩输入。");
	}

	private static void RequireLazerWindow(Playfield field, nint window)
	{
		WindowDisplayObservation windowDisplayObservation = WindowsDisplay.Observe(window);
		windowDisplayObservation.RequireVisible();
		if (windowDisplayObservation.Client != field.Client || ((object)field.Output != null && (object)windowDisplayObservation.Output != null && field.Output != windowDisplayObservation.Output))
		{
			throw new IOException("lazer 游戏窗口、DPI 或显示输出已变化，输入停止。");
		}
	}

	private async Task<RunResult> MonitorPassive(Beatmap map, QueueRequest item, nint window, CancellationToken ct)
	{
		QueueRequest item2 = item;
		NativeKeyboardLayouts layouts = new NativeKeyboardLayouts();
		KeyboardLayoutInfo initial = layouts.Read(window);
		if (initial.Handle == 0)
		{
			throw new IOException("游戏键盘布局未确认。");
		}
		Stopwatch watch = Stopwatch.StartNew();
		WindowDisplayObservation baseline = WindowsDisplay.Observe(window);
		baseline.RequireVisible();
		double nextLayout = 0.0;
		PlaybackPhase? phase = null;
		bool escapeDown = false;
		GameSnapshot obj = await PassivePlayback.Run(map, item2.Mods, startSequence, Opening, delegate
		{
			GameSnapshot snapshot = client.Snapshot;
			ClockObservation clockObservation = client.Clock.Observe();
			double totalMilliseconds = Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds;
			int state = snapshot.State;
			bool flag2 = ((state == 5 || state == 7) ? true : false);
			bool flag3 = flag2;
			if (flag3)
			{
				clockObservation = clockObservation with
				{
					Context = snapshot
				};
			}
			bool flag4 = (Native.GetAsyncKeyState(27) & 0x8000) != 0;
			bool exitKey = flag4 && !escapeDown;
			escapeDown = flag4;
			bool retryKey = ((uint)Native.GetAsyncKeyState(17) & 0x8000u) != 0 && (Native.GetAsyncKeyState(82) & 0x8000) != 0;
			return new PassiveFrame(clockObservation, watch.Elapsed.TotalMilliseconds, flag3 ? totalMilliseconds : client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency, client.Connected, totalMilliseconds, exitKey, retryKey);
		}, delegate
		{
			Focus(window);
			CheckSession(client.Snapshot);
			InputGuard.Heartbeat();
			if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
			{
				throw new OperationCanceledException("F12 emergency stop", ct);
			}
			if (watch.Elapsed.TotalMilliseconds >= nextLayout)
			{
				WindowDisplayObservation current = WindowsDisplay.Observe(window);
				PassivePlayback.RequireWindow(baseline, current);
				NativeKeyboardLayouts.RequireUnchanged(layouts, window, initial);
				ImeSession.RequireClosed(window);
				nextLayout = watch.Elapsed.TotalMilliseconds + 100.0;
			}
		}, new NativeInputSink(initial.Handle), () => (Native.GetAsyncKeyState(32) & 0x8000) != 0, delegate(OpeningDiagnostic d)
		{
			openingDiagnostics.Add(d);
			if (d.Event == "skip-observed")
			{
				introSkips++;
			}
		}, delegate(ClockDecision d, ClockObservation o)
		{
			OverlayPhase = d.Phase;
			if (phase != d.Phase)
			{
				phase = d.Phase;
				AppLog.Info("passive-playback", d.Reason, new
				{
					Strategy = ExecutionPolicy.For(item2.Mods),
					Phase = d.Phase.ToString(),
					Raw = o.Raw,
					Estimated = o.Estimated
				});
				Record(clockTransitions, new ClockTrace(watch.Elapsed.TotalMilliseconds, o, d.Phase.ToString(), d.Reason));
			}
		}, ct, null, delegate(OwnedKeyPulse? p)
		{
			Volatile.Write(ref introPulse, p);
		});
		GameSnapshot gameSnapshot = null;
		if (obj.State == 7)
		{
			gameSnapshot = await ReadPassiveScore(map, item2.Mods, window, ct);
		}
		bool flag = ExecutionPolicy.For(item2.Mods) == ExecutionStrategy.Practice;
		return new RunResult(map.Display, map.Hash, flag ? "练习完成" : "观看完成", item2.TargetAccuracy, null, gameSnapshot?.Accuracy, gameSnapshot?.Misses, DateTimeOffset.Now)
		{
			Completion = (flag ? RunCompletion.PracticeFinished : RunCompletion.WatchingFinished),
			Client = item2.Client,
			ClientVersion = gameSnapshot?.Lazer?.Version,
			ActualComponents = gameSnapshot?.Lazer?.Components,
			Mods = item2.Mods,
			Mode = item2.Mode,
			ActualN300 = gameSnapshot?.N300,
			ActualN100 = gameSnapshot?.N100,
			ActualN50 = gameSnapshot?.N50,
			ObservedResultMods = (int?)gameSnapshot?.Mods,
			ExpectedObjects = map.Objects.Count
		};
	}

	private async Task<GameSnapshot?> ReadPassiveScore(Beatmap map, Mods mods, nint window, CancellationToken ct)
	{
		Beatmap map2 = map;
		GameSnapshot obj = await ResultReadback.Collect(map2, mods, GameProcessId, () => ResultReadback.Latest(client.Snapshot, client.Clock.Observe().Context), () => client.Connected, delegate
		{
			Focus(window);
			InputGuard.Heartbeat();
			if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
			{
				throw new OperationCanceledException("F12 emergency stop", ct);
			}
			if (((uint)Native.GetAsyncKeyState(17) & 0x8000u) != 0 && ((uint)Native.GetAsyncKeyState(82) & 0x8000u) != 0)
			{
				throw new IOException("成绩读取时用户手动重试，本项保留未完成。");
			}
		}, CheckSession, delegate(string stage)
		{
			GameSnapshot snapshot = client.Snapshot;
			ClockObservation clockObservation = client.Clock.Observe();
			AppLog.Info("result-readback", stage, new
			{
				WebsocketState = snapshot.State,
				WebsocketAgeMs = Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds,
				ClockState = clockObservation.Context.State,
				ClockAgeMs = Stopwatch.GetElapsedTime(clockObservation.Context.Received).TotalMilliseconds,
				Sequence = clockObservation.Sequence,
				Raw = clockObservation.Raw,
				WebsocketHashMatches = snapshot.Hash.Equals(map2.Hash, StringComparison.OrdinalIgnoreCase),
				ClockHashMatches = clockObservation.Context.Hash.Equals(map2.Hash, StringComparison.OrdinalIgnoreCase)
			});
		}, ct);
		if ((object)obj == null)
		{
			this.Status?.Invoke("本局正常结束，但未取得完整稳定成绩；记录完成状态，成绩保留未取得。");
		}
		return obj;
	}

	private Playfield ReadLayout(nint window)
	{
		WindowDisplayObservation windowDisplayObservation = WindowsDisplay.Observe(window);
		lastLayoutDiagnostic = LayoutDiagnostic.Capture(client, windowDisplayObservation, "layout-read");
		GameSnapshot snapshot = client.Snapshot;
		if (!client.Connected)
		{
			throw new IOException("状态服务已断开，等待重新连接；未采用缓存视口。");
		}
		if (snapshot.Client == GameClientKind.Lazer)
		{
			return ClientAdapters.For(snapshot.Client).ReadField(window, snapshot);
		}
		LayoutReadiness.RequireFresh(snapshot, Stopwatch.GetTimestamp(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), layoutReceivedAfter, layoutSettingsAfter);
		Playfield playfield = Playfield.Read(window, Calibration, snapshot.Display, windowDisplayObservation);
		lastLayoutDiagnostic = lastLayoutDiagnostic with
		{
			Viewport = playfield.Geometry,
			Source = playfield.Source
		};
		SupportedDisplay.Require(playfield.Geometry);
		if (playfield.OverrideInvalidated)
		{
			Calibration = null;
			this.CalibrationInvalidated?.Invoke();
			this.Status?.Invoke("旧视口覆盖已失效，已自动恢复识别。");
		}
		return playfield;
	}

	private async Task<Playfield> WaitStableLayout(nint window, CancellationToken ct, Func<nint>? refreshWindow = null)
	{
		Stopwatch watch = Stopwatch.StartNew();
		LayoutStability stability = new LayoutStability();
		string error = "布局尚未稳定";
		while (watch.ElapsedMilliseconds < 5000)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				if (refreshWindow != null)
				{
					nint num = refreshWindow();
					if (num != window)
					{
						window = num;
						stability.Reset();
						layoutReceivedAfter = Stopwatch.GetTimestamp();
						layoutSettingsAfter = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
					}
				}
				lastLayoutDiagnostic = LayoutDiagnostic.Capture(client, WindowsDisplay.Observe(window), "waiting-stable-layout");
				if (Native.GetForegroundWindow() != window)
				{
					throw new IOException("游戏已连接，等待全屏游戏取得前台焦点；尚未开始输入。");
				}
				Playfield playfield = ReadLayout(window);
				if (stability.Observe(playfield, watch.Elapsed.TotalMilliseconds))
				{
					preparedField = playfield;
					AppLog.Info("display-layout", "Fresh foreground layout is stable", lastLayoutDiagnostic);
					this.Status?.Invoke($"自动视口 {playfield.Geometry.Width:0}×{playfield.Geometry.Height:0} · 客户区 {playfield.Client.Width:0}×{playfield.Client.Height:0} · DPI {playfield.Dpi} · {playfield.Source}");
					return playfield;
				}
			}
			catch (Exception ex) when (((ex is InvalidOperationException || ex is IOException) ? 1 : 0) != 0)
			{
				stability.Reset();
				error = ex.Message;
			}
			await Task.Delay(25, ct);
		}
		throw new IOException("开局布局未稳定：" + error);
	}

	private async Task Select(Beatmap map, nint window, CancellationToken ct)
	{
		await Wait(() => client.Snapshot.State == 5, 8000, ct, "请先返回单人选歌界面；当前界面不支持自动导航。");
		if (client.Snapshot.Client == GameClientKind.Lazer)
		{
			await WaitLazerSongSearch(() => client.Snapshot, delegate
			{
				Focus(window);
				InputGuard.Heartbeat();
				CheckSession(client.Snapshot);
				if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
				{
					throw new OperationCanceledException("F12 emergency stop", ct);
				}
			}, ct);
			if (string.Equals(client.Snapshot.Hash, map.Hash, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
		}
		if (client.Snapshot.Client != GameClientKind.Lazer)
		{
			await Chord(17, 49, window, ct);
		}
		await navigation.ClearSearch(32, ct);
		string text = $"{map.Artist} {map.Title} {map.Creator} {map.Difficulty}";
		await navigation.Type(text, ct);
		await Task.Delay(750, ct);
		HashSet<string> seen = new HashSet<string>();
		int unchanged = 0;
		Stopwatch selectionWatch = Stopwatch.StartNew();
		for (int attempt = 0; attempt < 64; attempt++)
		{
			if (selectionWatch.ElapsedMilliseconds >= 12000)
			{
				break;
			}
			ct.ThrowIfCancellationRequested();
			if (string.Equals(client.Snapshot.Hash, map.Hash, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			string hash = client.Snapshot.Hash;
			if (hash.Length > 0)
			{
				seen.Add(hash);
			}
			await Tap(40, window, ct);
			Stopwatch update = Stopwatch.StartNew();
			while (client.Snapshot.Hash == hash && update.ElapsedMilliseconds < 1200)
			{
				ct.ThrowIfCancellationRequested();
				await Task.Delay(25, ct);
			}
			string hash2 = client.Snapshot.Hash;
			if (hash2 == hash)
			{
				int num = unchanged + 1;
				unchanged = num;
				if (num >= 3)
				{
					break;
				}
				continue;
			}
			unchanged = 0;
			if (string.Equals(hash2, map.Hash, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			if (hash2.Length > 0 && seen.Contains(hash2))
			{
				break;
			}
		}
		throw new InvalidOperationException("搜索结果中未选中目标难度。本地文件存在不代表游戏已导入；请在游戏完成导入，并检查搜索、收藏夹或难度筛选。");
	}

	internal static void RequireLazerSongSearch(GameSnapshot snapshot)
	{
		if (snapshot.Client == GameClientKind.Lazer && snapshot.State == 5 && snapshot.Received != 0L && !(Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds > 1000.0) && !(snapshot.Lazer?.Version != "2026.1117.0"))
		{
			LazerNavigation lazerNavigation = snapshot.Lazer.Navigation;
			if ((object)lazerNavigation != null && lazerNavigation.Fresh(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) && lazerNavigation.ModsVisible == false && lazerNavigation.SearchFocused == false)
			{
				return;
			}
		}
		throw new IOException("lazer 选歌搜索状态尚未确认，请关闭 Mods 面板；未发送选歌输入。");
	}

	internal static async Task WaitLazerSongSearch(Func<GameSnapshot> observe, Action guard, CancellationToken ct, int timeoutMs = 3000)
	{
		GameSnapshot initial = observe();
		long after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		Stopwatch watch = Stopwatch.StartNew();
		long first = 0L;
		long last = 0L;
		int samples = 0;
		while (watch.ElapsedMilliseconds < timeoutMs)
		{
			ct.ThrowIfCancellationRequested();
			guard();
			GameSnapshot gameSnapshot = observe();
			if (gameSnapshot.Client == GameClientKind.Lazer && gameSnapshot.State == 5)
			{
				int? processId = gameSnapshot.ProcessId;
				if (processId.HasValue && processId.GetValueOrDefault() > 0 && gameSnapshot.ProcessId == initial.ProcessId && !(gameSnapshot.Hash != initial.Hash) && !(gameSnapshot.Lazer?.Version != "2026.1117.0") && gameSnapshot.Received != 0L && !(Stopwatch.GetElapsedTime(gameSnapshot.Received).TotalMilliseconds > 1000.0))
				{
					long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
					LazerNavigation lazerNavigation = gameSnapshot.Lazer.Navigation;
					if ((object)lazerNavigation != null && lazerNavigation.ReadAt >= after && lazerNavigation.Fresh(now))
					{
						if (lazerNavigation.ModsVisible.GetValueOrDefault())
						{
							throw new IOException("请先关闭 lazer Mods 面板；未发送选歌输入。");
						}
						if (lazerNavigation.SearchFocused == false)
						{
							if (samples == 0)
							{
								first = lazerNavigation.ReadAt;
							}
							if (last != lazerNavigation.ReadAt)
							{
								last = lazerNavigation.ReadAt;
								samples++;
							}
							if (samples >= 3 && lazerNavigation.ReadAt - first >= 200)
							{
								RequireLazerSongSearch(gameSnapshot);
								return;
							}
						}
						else
						{
							samples = 0;
							last = 0L;
						}
					}
					else
					{
						samples = 0;
						last = 0L;
					}
					await Task.Delay(20, ct);
					continue;
				}
			}
			throw new IOException("等待选歌就绪期间客户端、谱面、焦点或数据有效性改变；未发送导航输入。");
		}
		LazerNavigation lazerNavigation2 = observe().Lazer?.Navigation;
		AppLog.Info("native-song-select", "Read-only song-select readiness timed out", new
		{
			Schema = lazerNavigation2?.Schema,
			ReadAt = lazerNavigation2?.ReadAt,
			ModsVisible = lazerNavigation2?.ModsVisible,
			SearchFocused = lazerNavigation2?.SearchFocused
		});
		throw new IOException("lazer 已返回选歌，但选歌搜索状态未在限定时间内稳定；未发送导航输入。");
	}

	private async Task ApplyMods(Mods mods, nint window, CancellationToken ct)
	{
		Focus(window);
		if (client.Snapshot.Client == GameClientKind.Lazer)
		{
			await navigation.ApplyLazerMods(mods, () => client.Snapshot, ct);
		}
		else
		{
			await navigation.ApplyMods(mods, ct);
		}
	}

	private void Play(PlayPlan plan, nint window, CancellationToken ct, QueueRequest item)
	{
		PlayPlan plan2 = plan;
		GameSnapshot snapshot = client.Snapshot;
		NativeKeyboardLayouts layouts = new NativeKeyboardLayouts();
		KeyboardLayoutInfo initialLayout = layouts.Read(window);
		if (initialLayout.Handle == 0)
		{
			throw new InvalidOperationException("开局键盘扫描码布局未确认。");
		}
		HitKeyResolution hitKeyResolution = HitKeys.Resolve(snapshot, item.CustomHitKeys, item.HitKeyFirst, item.HitKeySecond, item.HitKeyUsage);
		AppLog.Info("hit-keys", hitKeyResolution.Summary, new
		{
			HitKeyUsage = hitKeyResolution.Usage.ToString(),
			Custom = hitKeyResolution.Custom,
			SameKey = hitKeyResolution.SameKey
		});
		PlaybackLoopBudget budget = new PlaybackLoopBudget();
		playbackLoop = budget;
		PlaybackContextGuard playbackContextGuard = new PlaybackContextGuard(delegate
		{
			NativeKeyboardLayouts.RequireUnchanged(layouts, window, initialLayout);
		}, delegate
		{
			ImeSession.RequireClosed(window);
		}, budget.At);
		InputSession session = new InputSession(hitKeyResolution.First, hitKeyResolution.Second, initialLayout.Handle, null, budget.RequireFreshInput, budget.At, hitKeyResolution.Usage);
		Volatile.Write(ref input, session);
		this.cursorOwnership = session.Ownership;
		session.Moved += delegate(Vec screen)
		{
			mouseSends++;
			Vec valueOrDefault = firstMouse.GetValueOrDefault();
			if (!firstMouse.HasValue)
			{
				valueOrDefault = screen;
				firstMouse = valueOrDefault;
			}
			lastMouse = screen;
		};
		Playfield field = preparedField ?? throw new IOException("开局布局未确认。");
		if (!field.SameLayout(ReadLayout(window)))
		{
			throw new IOException("开局布局已变化，请再次运行自动识别。");
		}
		Vec pos = field.ToOsu(Native.ActualCursor());
		Stopwatch watch = Stopwatch.StartNew();
		double last = watch.Elapsed.TotalSeconds;
		session.Released += delegate(int side)
		{
			sentReleases++;
			double now = client.Clock.Now;
			Record(inputTiming, new PlaybackKeyLog(-1, side, Down: false, Sample(now), now, Sample(now), watch.Elapsed.TotalMilliseconds, client.ClockSource, "owned-key release"));
		};
		bool wasJoining = true;
		bool initialKeys = true;
		CursorJoin join = null;
		OpeningWander wander = null;
		bool needHumanJoin = true;
		bool flag = false;
		bool wanderDecided = false;
		OpeningPolicy openingPolicy = new OpeningPolicy(Opening);
		OwnedKeyPulse pulse = new OwnedKeyPulse(new NativeInputSink(initialLayout.Handle), 32);
		try
		{
			Volatile.Write(ref introPulse, pulse);
			double num = plan2.Map.Objects[0].Start - plan2.Map.PreemptMs;
			PlaybackClockGate playbackClockGate = new PlaybackClockGate(plan2.Map.Hash, plan2.Mods, plan2.Map.Objects[0].Start, startSequence);
			LazerRunGate lazerRunGate = ((plan2.Map.Client == GameClientKind.Lazer) ? new LazerRunGate(plan2.Map.Hash, snapshot.Lazer.Version, plan2.Map.Objects[0].Start, plan2.Map.Duration, startSequence, plan2.Mods) : null);
			bool flag2 = false;
			double num2 = Math.Max(plan2.Map.Duration, plan2.KeyIntervals.Select((PlannedKeyInterval k) => k.End).DefaultIfEmpty(plan2.Map.Duration).Max());
			InputCompletionGate inputCompletionGate = new InputCompletionGate(num2);
			PlaybackPhase? playbackPhase = null;
			long num3 = 0L;
			double num4 = 0.0;
			double num5 = 0.0;
			MechanicalTimeline mechanicalTimeline = ((plan2.Mode == AimMode.Mechanical) ? new MechanicalTimeline(plan2) : null);
			bool flag3 = false;
			PreciseKeyTimeline preciseKeyTimeline = new PreciseKeyTimeline(plan2.KeyIntervals);
			double num6 = 0.0;
			Native.timeBeginPeriod(1u);
			try
			{
				while (true)
				{
					budget.BeginIteration();
					pulse.Tick(watch.Elapsed.TotalMilliseconds);
					ct.ThrowIfCancellationRequested();
					Focus(window);
					if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
					{
						throw new OperationCanceledException("F12 emergency stop", ct);
					}
					GameSnapshot snapshot2 = client.Snapshot;
					if (snapshot2.State == 7)
					{
						session.Release();
						ClockObservation clockObservation = client.Clock.Observe()with
						{
							Context = snapshot2
						};
						ClockDecision clockDecision = ((lazerRunGate == null) ? playbackClockGate.Step(clockObservation, watch.Elapsed.TotalMilliseconds, client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency) : lazerRunGate.Step(clockObservation, watch.Elapsed.TotalMilliseconds, Stopwatch.GetElapsedTime(snapshot2.Received).TotalMilliseconds, client.Clock.AdvanceAgeMs, Stopwatch.Frequency));
						if (clockDecision.Phase == PlaybackPhase.Finished)
						{
							break;
						}
						if (clockDecision.Phase == PlaybackPhase.WaitingResult)
						{
							PauseLoop(2);
							continue;
						}
						throw new IOException("未确认本局正常结束，未读取历史成绩。");
					}
					CheckSession(snapshot2);
					if (plan2.Map.Client == GameClientKind.Lazer && snapshot2.ProcessId != snapshot.ProcessId)
					{
						throw new IOException("lazer 状态服务实例已改变，输入停止。");
					}
					if (lazerRunGate != null && inputCompletionGate.Observe(client.Clock.Now, watch.Elapsed.TotalMilliseconds, snapshot2.Paused.GetValueOrDefault()))
					{
						session.Release();
						flag2 = true;
					}
					if (watch.Elapsed.TotalMilliseconds >= num6)
					{
						budget.At("geometry guards");
						if (lazerRunGate != null)
						{
							RequireLazerWindow(field, window);
						}
						if (!flag2 && !ReadLayout(window).SameLayout(field))
						{
							throw new IOException("游戏窗口或 DPI 已变化，请重新识别视口后运行。请确认客户端 DPI 感知与 Windows 显示缩放一致。");
						}
						num6 = watch.Elapsed.TotalMilliseconds + 50.0;
					}
					budget.At("state and clock read");
					if (!client.Connected || client.Clock.SampleAgeMs > 250.0 || Stopwatch.GetElapsedTime(snapshot2.Received).TotalMilliseconds > 1000.0)
					{
						throw new IOException("游戏状态或歌曲时钟已过期，已释放按键。");
					}
					if (!string.Equals(snapshot2.Hash, plan2.Map.Hash, StringComparison.OrdinalIgnoreCase) || ModRules.Normalize(snapshot2.Mods) != plan2.Mods)
					{
						throw new IOException("谱面或 Mod 状态发生变化。");
					}
					if (snapshot2.State == 7 || (snapshot2.Failed && !plan2.Mods.HasFlag(Mods.NF)))
					{
						session.Release();
						break;
					}
					if (snapshot2.State != 2)
					{
						throw new IOException("游玩状态意外改变，已停止输入。");
					}
					ClockObservation clockObservation2 = LazerPauseStatus.ForClock(client.Clock.Observe(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
					double estimated = clockObservation2.Estimated;
					budget.ObserveFrame();
					double totalSeconds = watch.Elapsed.TotalSeconds;
					double num7 = totalSeconds - last;
					last = totalSeconds;
					ClockDecision clockDecision2 = ((lazerRunGate == null) ? playbackClockGate.Step(clockObservation2, totalSeconds * 1000.0, client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency) : lazerRunGate.Step(clockObservation2, totalSeconds * 1000.0, client.Clock.SampleAgeMs, client.Clock.AdvanceAgeMs, Stopwatch.Frequency));
					OverlayPhase = clockDecision2.Phase;
					if (clockDecision2.Reason.Contains("intro skip; synchronizing"))
					{
						introSkips++;
						openingDiagnostics.Add(new OpeningDiagnostic("skip-observed", estimated, clockDecision2.Reason));
						ResetOpening();
					}
					if (playbackPhase != clockDecision2.Phase || clockDecision2.Rejoin)
					{
						AppLog.Info("clock", clockDecision2.Reason, new
						{
							Phase = clockDecision2.Phase.ToString(),
							Raw = clockObservation2.Raw,
							Estimated = clockObservation2.Estimated,
							Source = clockObservation2.Source
						});
						Record(clockTransitions, new ClockTrace(totalSeconds * 1000.0, clockObservation2, clockDecision2.Phase.ToString(), clockDecision2.Reason));
						playbackPhase = clockDecision2.Phase;
					}
					if (clockObservation2.Sequence != num3 || clockDecision2.Phase == PlaybackPhase.Stopped)
					{
						clockTrace.Enqueue(new ClockTrace(totalSeconds * 1000.0, clockObservation2, clockDecision2.Phase.ToString(), clockDecision2.Reason));
						num3 = clockObservation2.Sequence;
						while (clockTrace.Count > 0 && clockTrace.Peek().WallMs < totalSeconds * 1000.0 - 10000.0)
						{
							clockTrace.Dequeue();
						}
					}
					if (clockDecision2.Phase == PlaybackPhase.Finished)
					{
						session.Release();
						break;
					}
					if (clockDecision2.Phase == PlaybackPhase.Stopped)
					{
						throw new IOException(ClockStopText.Describe(clockDecision2.Reason, "歌曲时钟保护停止："));
					}
					if (flag2)
					{
						session.Release();
						PauseLoop(2);
						continue;
					}
					if (lazerRunGate != null && estimated >= num2)
					{
						session.Release();
						flag2 = true;
						PauseLoop(2);
						continue;
					}
					bool flag4 = num7 > 0.05 && (join != null || flag3);
					PlaybackPhase phase;
					if (flag4)
					{
						phase = clockDecision2.Phase;
						bool flag5 = ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused) ? true : false);
						flag4 = !flag5;
					}
					if (flag4)
					{
						throw budget.Stall("loop interval", num7 * 1000.0);
					}
					phase = clockDecision2.Phase;
					if ((phase == PlaybackPhase.WaitingClock || phase == PlaybackPhase.Paused) ? true : false)
					{
						session.Release();
						ResetOpening();
						PauseLoop(2);
						continue;
					}
					if (clockDecision2.Rejoin && mechanicalTimeline != null)
					{
						session.Release();
						if (flag3)
						{
							mechanicalTimeline.Resume(Sample(estimated));
						}
						flag3 = true;
						last = watch.Elapsed.TotalSeconds;
						continue;
					}
					if (clockDecision2.Rejoin)
					{
						session.Release();
						needHumanJoin = true;
						join = null;
						wander = null;
						wanderDecided = false;
					}
					bool attempted = openingPolicy.Attempted;
					budget.At("opening and join");
					if (openingPolicy.TrySkip(estimated, plan2.Map.Objects[0].Start, plan2.Map.PreemptMs, ModRules.Rate(plan2.Mods), synchronized: true, flag, (Native.GetAsyncKeyState(32) & 0x8000) != 0))
					{
						NativeKeyboardLayouts.RequireUnchanged(layouts, window, initialLayout);
						ImeSession.RequireClosed(window);
						session.Release();
						bool flag6 = pulse.Start(watch.Elapsed.TotalMilliseconds, (Native.GetAsyncKeyState(32) & 0x8000) != 0);
						openingDiagnostics.Add(new OpeningDiagnostic("automatic-skip", estimated, flag6 ? "one owned Space pulse" : "user-held Space; waiting normally"));
					}
					else if (!attempted && openingPolicy.Attempted)
					{
						openingDiagnostics.Add(new OpeningDiagnostic("automatic-skip", estimated, "user-held Space; waiting normally"));
					}
					if (mechanicalTimeline == null && needHumanJoin)
					{
						double num8 = (num - estimated) / ModRules.Rate(plan2.Mods);
						if (!flag && Opening.HumanWander && num8 > 0.0)
						{
							if (!wanderDecided)
							{
								pos = field.ToOsu(Native.ActualCursor());
								ViewportGeometry geometry = field.Geometry;
								Vec vec = field.ToOsu(new Vec(geometry.X, geometry.Y));
								Vec vec2 = field.ToOsu(new Vec(geometry.X + geometry.Width, geometry.Y + geometry.Height));
								wanderDecided = true;
								double num9 = Vec.Distance(pos, plan2.Map.Objects[0].Position);
								double num10 = 1000.0 * Math.Max(0.15, Math.Max(1.875 * num9 / (plan2.Profile.MaxSpeed * 0.7), Math.Sqrt(5.774 * num9 / (plan2.Profile.MaxAcceleration * 0.5))));
								bool flag7 = pos.X >= vec.X && pos.X <= vec2.X && pos.Y >= vec.Y && pos.Y <= vec2.Y;
								if (num8 < 1000.0 || !flag7 || plan2.Map.PreemptMs / ModRules.Rate(plan2.Mods) < num10 + 200.0)
								{
									openingDiagnostics.Add(new OpeningDiagnostic("wander-cancel", estimated, (!flag7) ? "actual cursor outside viewport" : ((num8 < 1000.0) ? "short intro" : "insufficient entry margin")));
								}
								else
								{
									wander = new OpeningWander(pos, estimated, num, ModRules.Rate(plan2.Mods), plan2.Profile.Seed, field.ToOsu(new Vec(geometry.X, geometry.Y)), field.ToOsu(new Vec(geometry.X + geometry.Width, geometry.Y + geometry.Height)));
									openingDiagnostics.Add(new OpeningDiagnostic("wander-start", estimated, "human-only low-frequency movement"));
								}
							}
							if (wander != null)
							{
								NativeKeyboardLayouts.RequireUnchanged(layouts, window, initialLayout);
								ImeSession.RequireClosed(window);
								session.Apply(field.ToScreen(wander.At(estimated)), 0, ct);
							}
							PauseLoop(1);
						}
						else if (estimated < plan2.PerceivedTimes[0])
						{
							session.Release();
							PauseLoop(1);
						}
						else
						{
							openingDiagnostics.Add(new OpeningDiagnostic("human-join", estimated, (wander == null) ? "wander disabled or insufficient intro margin" : "wander stopped; joining from actual cursor"));
							wander = null;
							BuildJoin(estimated);
						}
						continue;
					}
					if (mechanicalTimeline != null)
					{
						budget.At("mechanical timeline");
						if (!flag3)
						{
							throw new IOException("机械轨迹尚未同步。");
						}
						double at = Sample(estimated);
						if (at < plan2.PerceivedTimes[0])
						{
							session.Release();
							PauseLoop(1);
							continue;
						}
						if (estimated > plan2.Map.Duration + 300.0)
						{
							break;
						}
						playbackContextGuard.Require();
						budget.At("mechanical dispatch");
						CursorOwnership cursorOwnership = this.cursorOwnership;
						if (cursorOwnership != null && !cursorOwnership.StartupProbePassed)
						{
							session.Release();
							session.Apply(field.ToScreen((lazerRunGate == null) ? plan2.At(at).Position : LazerPlayback.Aim(plan2, at)), 0, ct);
							last = watch.Elapsed.TotalSeconds;
							PauseLoop(1);
							continue;
						}
						KeyUpdate keyUpdate = mechanicalTimeline.Update(at);
						skipped.AddRange(keyUpdate.Skipped);
						omittedSkippedKeys += keyUpdate.OmittedSkipped;
						foreach (KeyDispatch change in keyUpdate.Changes)
						{
							if (change.Down)
							{
								playbackContextGuard.Require(pressing: true);
							}
							Vec osu = ((change.Down && change.Reason != "resume hold") ? plan2.Map.Objects[change.ObjectIndex].Position : ((lazerRunGate == null) ? plan2.At(at).Position : LazerPlayback.Aim(plan2, at)));
							KeyUpdate update = new KeyUpdate(0, new global::_003C_003Ez__ReadOnlySingleElementList<KeyDispatch>(change), Array.Empty<SkippedKey>());
							session.Apply(field.ToScreen(osu), update, ct, delegate(KeyDispatch e)
							{
								TrackDispatch(e, at, watch);
							});
						}
						session.Apply(field.ToScreen((lazerRunGate == null) ? plan2.At(at).Position : LazerPlayback.Aim(plan2, at)), new KeyUpdate(keyUpdate.Mask, Array.Empty<KeyDispatch>(), Array.Empty<SkippedKey>()), ct, delegate
						{
						});
						flag |= keyUpdate.Changes.Any((KeyDispatch e) => e.Down);
						playbackClockGate.MarkPlaying(flag);
						if (flag)
						{
							lazerRunGate?.MarkPressed();
						}
						if (totalSeconds >= num4)
						{
							Record(cursorTrace, new CursorTelemetry(totalSeconds * 1000.0, estimated, field.ToScreen(plan2.At(at).Position), null));
							num4 = totalSeconds + 0.02;
						}
						PauseLoop(1);
						continue;
					}
					if (join == null)
					{
						throw new IOException("轨迹尚未同步。");
					}
					budget.At("human trajectory");
					if (estimated > plan2.Map.Duration + 300.0)
					{
						break;
					}
					double sample = Sample(estimated);
					if (sample < join.Start)
					{
						session.Release();
						PauseLoop(1);
						continue;
					}
					PlannedFrame plannedFrame = plan2.At(sample);
					bool flag8 = sample < join.End;
					pos = (flag8 ? join.At(sample) : plannedFrame.Position);
					playbackContextGuard.Require();
					budget.At("human dispatch");
					if (!flag8)
					{
						CursorOwnership cursorOwnership = this.cursorOwnership;
						if (cursorOwnership == null || cursorOwnership.StartupProbePassed)
						{
							if (wasJoining)
							{
								HitObject hitObject = plan2.Map.Objects[0];
								if (initialKeys && Vec.Distance(pos, hitObject.Position) <= plan2.Map.Radius)
								{
									preciseKeyTimeline.Start(sample, hitObject.Index, hitObject.Start + ClientRules.Window(plan2.Map, 50), 20.0 * ModRules.Rate(plan2.Mods));
								}
								else
								{
									preciseKeyTimeline.Resume(sample);
								}
								initialKeys = false;
								wasJoining = false;
							}
							KeyUpdate keyUpdate2 = preciseKeyTimeline.Update(sample);
							flag |= keyUpdate2.Changes.Any((KeyDispatch e) => e.Down);
							playbackClockGate.MarkPlaying(flag);
							if (flag)
							{
								lazerRunGate?.MarkPressed();
							}
							skipped.AddRange(keyUpdate2.Skipped);
							omittedSkippedKeys += keyUpdate2.OmittedSkipped;
							if (keyUpdate2.Changes.Any((KeyDispatch e) => e.Down))
							{
								playbackContextGuard.Require(pressing: true);
							}
							session.Apply(field.ToScreen(pos), keyUpdate2, ct, delegate(KeyDispatch edge)
							{
								TrackDispatch(edge, sample, watch);
							});
							goto IL_1b88;
						}
					}
					session.Apply(field.ToScreen(pos), 0, ct);
					if (!flag8)
					{
						preciseKeyTimeline.Resume(sample);
					}
					goto IL_1b88;
					IL_1b88:
					Vec sent = field.ToScreen(pos);
					if (totalSeconds >= num4)
					{
						Vec? actual = null;
						if (totalSeconds >= num5)
						{
							if (Native.GetCursorPos(out var point))
							{
								actual = new Vec(point.X, point.Y);
							}
							num5 = totalSeconds + 0.1;
						}
						Record(cursorTrace, new CursorTelemetry(totalSeconds * 1000.0, estimated, sent, actual));
						num4 = totalSeconds + 0.02;
					}
					PauseLoop(1);
				}
			}
			finally
			{
				budget.At("playback stopped");
				EmergencyRelease();
				Volatile.Write(ref introPulse, null);
				Volatile.Write(ref input, null);
				Native.timeEndPeriod(1u);
			}
		}
		finally
		{
			if (pulse != null)
			{
				((IDisposable)pulse).Dispose();
			}
		}
		void BuildJoin(double song)
		{
			session.Release();
			pos = field.ToOsu(Native.ActualCursor());
			NativeKeyboardLayouts.RequireUnchanged(layouts, window, initialLayout);
			ImeSession.RequireClosed(window);
			double totalMilliseconds = watch.Elapsed.TotalMilliseconds;
			join = CursorJoin.Build(plan2, pos, Sample(song), initialKeys);
			wasJoining = true;
			needHumanJoin = false;
			Record(entries, new EntryDiagnostic(join.Start, join.End, pos, join.MissedObjects));
			openingDiagnostics.Add(new OpeningDiagnostic("entry-scheduled", song, $"start={join.Start:F1}; end={join.End:F1}; first={plan2.Map.Objects[0].Start:F1}; affected={join.MissedObjects.Count}"));
			if (join.MissedObjects.Count > 0)
			{
				this.Status?.Invoke("接入受动作上限限制，受影响物件：" + string.Join(",", join.MissedObjects));
			}
			if (watch.Elapsed.TotalMilliseconds - totalMilliseconds > 40.0)
			{
				throw new IOException("轨迹接入初始化超过预算，已停止。");
			}
			last = watch.Elapsed.TotalSeconds;
		}
		void PauseLoop(int milliseconds)
		{
			budget.At("sleep / scheduler wait");
			Thread.Sleep(milliseconds);
			budget.At("awake");
		}
		void ResetOpening()
		{
			pulse.Release();
			wander = null;
			join = null;
			needHumanJoin = true;
			wanderDecided = false;
		}
		double Sample(double raw)
		{
			return PlaybackTiming.SampleTime(raw, plan2.Mods, lead);
		}
	}

	private void TrackDispatch(KeyDispatch edge, double sample, Stopwatch watch)
	{
		if (edge.Down)
		{
			sentPresses++;
			lastDispatchedObject = edge.ObjectIndex;
		}
		else
		{
			sentReleases++;
		}
		double now = client.Clock.Now;
		Record(inputTiming, new PlaybackKeyLog(edge.ObjectIndex, edge.Side, edge.Down, edge.PlannedTime, now, sample, watch.Elapsed.TotalMilliseconds, client.ClockSource, edge.Reason));
	}

	private void Record<T>(List<T> list, T value)
	{
		if (DetailedDiagnostics)
		{
			if (diagnosticBytes + 1024 > 20971520)
			{
				diagnosticsTruncated = true;
				return;
			}
			diagnosticBytes += 1024L;
			list.Add(value);
		}
	}

	private void Stage(PreparationStage stage, string message)
	{
		GameSnapshot snapshot = client.Snapshot;
		double sampleAgeMs = client.Clock.SampleAgeMs;
		preparation.Add(new PreparationEvent(stage, message, DateTimeOffset.Now)
		{
			GameState = snapshot.State,
			LoginStatus = snapshot.LoginStatus,
			Connected = client.Connected,
			StateAgeMs = ((snapshot.Received == 0L) ? null : new double?(Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds)),
			ClockAgeMs = (double.IsFinite(sampleAgeMs) ? new double?(sampleAgeMs) : null),
			ClockSource = client.ClockSource
		});
		this.PreparationChanged?.Invoke(stage, message);
		this.Status?.Invoke(message);
	}

	private RunResult Details(RunResult result)
	{
		return result with
		{
			PlaybackLoop = playbackLoop?.Summary,
			OmittedSkippedKeys = omittedSkippedKeys,
			CursorOwnership = cursorOwnership?.Summary,
			SentPresses = sentPresses,
			SentReleases = sentReleases,
			LastDispatchedObject = lastDispatchedObject,
			Entries = entries.ToArray(),
			ClockTransitions = clockTransitions.ToArray(),
			ClockTrace = clockTrace.ToArray(),
			CursorTrace = cursorTrace.ToArray(),
			MouseSends = mouseSends,
			FirstMouse = firstMouse,
			LastMouse = lastMouse,
			Preparation = preparation.ToArray(),
			InputTiming = inputTiming.ToArray(),
			SkippedKeys = skipped.ToArray(),
			ClockSource = client.ClockSource,
			EnvironmentKey = environmentKey,
			PlaybackLeadMsReal = lead,
			ExperimentalTiming = false,
			OfflineOnly = RequireOffline
		};
	}

	public QueueRunner(TosuClient client)
	{
		this.client = client;
	}

	private void PublishFinished(int index, RunResult result)
	{
		Action<int, RunResult> finished = this.Finished;
		if (finished == null)
		{
			return;
		}
		Delegate[] invocationList = finished.GetInvocationList();
		for (int i = 0; i < invocationList.Length; i++)
		{
			Action<int, RunResult> action = (Action<int, RunResult>)invocationList[i];
			try
			{
				action(index, result);
			}
			catch (Exception error)
			{
				AppLog.Fault(error, "result-observer");
			}
		}
	}

	public Exception? TakeReleaseFailure()
	{
		Exception releaseFailure = ReleaseFailure;
		if (releaseFailure == null || Interlocked.Exchange(ref reportedReleaseFailure, releaseFailure) == releaseFailure)
		{
			return null;
		}
		return releaseFailure;
	}

	public void EmergencyRelease()
	{
		List<Exception> list = new List<Exception>();
		Volatile.Read(ref mouseOnly)?.Stop();
		try
		{
			Volatile.Read(ref introPulse)?.Dispose();
		}
		catch (Exception item)
		{
			list.Add(item);
		}
		try
		{
			Volatile.Read(ref keyboardOnly)?.Dispose();
		}
		catch (Exception item2)
		{
			list.Add(item2);
		}
		try
		{
			Volatile.Read(ref input)?.Dispose();
		}
		catch (Exception item3)
		{
			list.Add(item3);
		}
		if (list.Count > 0)
		{
			ReleaseFailure = new AggregateException("按键释放未确认，已停止队列，请释放击打键。", list);
			AppLog.Fault(ReleaseFailure, "input-release");
		}
	}

	public async Task Run(IReadOnlyList<QueueRequest> queue, HumanProfile profile, string executable, string resultDirectory, CancellationToken cancellation)
	{
		HumanProfile profile2 = profile;
		if (queue.Count == 0)
		{
			return;
		}
		Directory.CreateDirectory(resultDirectory);
		if (queue.Any((QueueRequest q) => (q.Control == ControlMode.KeysOnly && q.KeysOnlyTargetEnabled) || (q.Control == ControlMode.FullAutomation && ExecutionPolicy.SoftwareInput(q.Mods) && q.Mode == AimMode.Human)))
		{
			AccuracyPolicy.Validate();
		}
		ReleaseFailure = null;
		if (queue.Select((QueueRequest q) => q.Control).Distinct().Count() != 1)
		{
			throw new ArgumentException("整队操作方式不一致，已阻止运行。");
		}
		if (queue.Select((QueueRequest q) => q.Mode).Distinct().Count() != 1)
		{
			throw new ArgumentException("整队模式不一致，已阻止运行。");
		}
		if (queue.Select((QueueRequest q) => q.Client).Distinct().Count() != 1 || queue[0].Client != client.Snapshot.Client)
		{
			throw new IOException("队列与当前客户端不一致，请切换对应谱面库；未发送输入。");
		}
		foreach (QueueRequest item2 in queue)
		{
			if (item2.Control == ControlMode.KeysOnly)
			{
				new KeysOnlyJitter(item2.KeysOnlyDelayMsReal, 0).Validate();
			}
			try
			{
				ExecutionPolicy.Validate(item2.Control, item2.Mods);
			}
			catch (ArgumentException ex)
			{
				throw new ArgumentException("队列项 " + Path.GetFileNameWithoutExtension(item2.FilePath) + "：" + ex.Message, ex);
			}
			Beatmap beatmap = ClientAdapters.For(item2.Client).Read(item2.FilePath, item2.Mods);
			if (item2.ExpectedHash != null && !string.Equals(item2.ExpectedHash, beatmap.Hash, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("队列谱面已变化，请重新规划：" + beatmap.Display);
			}
		}
		frozenClient = queue[0].Client;
		int seed = RandomNumberGenerator.GetInt32(int.MaxValue);
		Random accuracyRandom = new Random(seed);
		double? previousTarget = null;
		InputGuard watchdog = await InputGuard.CreateAsync(cancellation);
		try
		{
			for (int index = 0; index < queue.Count; index++)
			{
				if (index > 0 && PauseBetweenItems)
				{
					this.Status?.Invoke("队列已暂停；取消勾选或按 F9 继续。");
				}
				while (index > 0 && PauseBetweenItems)
				{
					await Task.Delay(50, cancellation);
				}
				cancellation.ThrowIfCancellationRequested();
				QueueRequest original = queue[index];
				bool software = ExecutionPolicy.SoftwareInput(original.Mods);
				bool full = software && original.Control == ControlMode.FullAutomation;
				bool targetedKeys = original.Control == ControlMode.KeysOnly && original.KeysOnlyTargetEnabled;
				bool flag = targetedKeys || (full && original.Mode == AimMode.Human);
				double target = ((flag && AccuracyPolicy.Randomize) ? AccuracyPolicy.Draw(accuracyRandom, previousTarget) : original.TargetAccuracy);
				if (flag)
				{
					previousTarget = target;
				}
				QueueRequest item = original with
				{
					TargetAccuracy = target,
					Mods = ClientRules.EffectiveMods(original.Mods, original.Client)
				};
				keysOnlyAccuracySummary = null;
				keysOnlyJitterSummary = null;
				cursorOwnership = null;
				playbackLoop = null;
				omittedSkippedKeys = 0;
				LibraryMetadata metadata;
				Beatmap currentMap;
				PlayPlan currentPlan;
				AimOnlyPlan aimPlan;
				KeysOnlyPlan tapPlan;
				RunResult result;
				using (CancellationTokenSource itemCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
				{
					CancellationToken ct = itemCancellation.Token;
					await AppLog.RequireReady();
					sentPresses = 0L;
					sentReleases = 0L;
					lastDispatchedObject = null;
					openingDiagnostics.Clear();
					preparedField = null;
					diagnosticBytes = 0L;
					diagnosticsTruncated = false;
					introSkips = 0;
					entries.Clear();
					clockTrace.Clear();
					clockTransitions.Clear();
					cursorTrace.Clear();
					mouseSends = 0L;
					firstMouse = null;
					lastMouse = null;
					preparation.Clear();
					inputTiming.Clear();
					skipped.Clear();
					environmentKey = "";
					lead = 0.0;
					lastLayoutDiagnostic = null;
					layoutReceivedAfter = 0L;
					layoutSettingsAfter = 0L;
					RunResult obtained = null;
					bool saved = false;
					metadata = null;
					currentMap = null;
					currentPlan = null;
					aimPlan = null;
					tapPlan = null;
					try
					{
						Stage(PreparationStage.Planning, "正在读取谱面并规划动作；尚未启动游戏输入。");
						if (item.Client == GameClientKind.Lazer && original.Mods.HasFlag(Mods.ScoreV2))
						{
							this.Status?.Invoke("lazer 使用原生判定；ScoreV2 偏好已保留，未添加系统兼容 Mod。");
						}
						Beatmap map = await Task.Run(() => ClientAdapters.For(item.Client).Read(item.FilePath, item.Mods), ct);
						currentMap = map;
						if (item.ExpectedHash != null && !string.Equals(item.ExpectedHash, map.Hash, StringComparison.OrdinalIgnoreCase))
						{
							throw new IOException("队列谱面文件已变化，请刷新并重新规划。");
						}
						if (item.Client == GameClientKind.Lazer)
						{
							metadata = new LibraryMetadata(map.Hash, item.OriginalStars, "lazer-client.realm", null, null, null, DateTimeOffset.UtcNow);
						}
						else
						{
							try
							{
								metadata = LibraryEntry.Create(map, StarDatabase.Read(Path.Combine(Path.GetDirectoryName(executable), "osu!.db")), DateTimeOffset.UtcNow).Metadata;
							}
							catch (Exception ex2) when (((ex2 is IOException || ex2 is InvalidDataException || ex2 is FormatException || ex2 is NotSupportedException || ex2 is ArgumentException) ? 1 : 0) != 0)
							{
								this.Status?.Invoke("原始星级未知：" + ex2.Message);
							}
						}
						PlayPlan plan = null;
						if (item.Control == ControlMode.KeysOnly)
						{
							tapPlan = KeysOnlyPlanner.Build(map, item.Mods, targetedKeys ? new double?(item.TargetAccuracy) : null, new KeysOnlyJitter(item.KeysOnlyDelayMsReal, RandomNumberGenerator.GetInt32(int.MaxValue), item.KeysOnlyJitterDirection, item.KeysOnlyJitterShape, item.KeysOnlyJitterPeakMsReal, item.KeysOnlyEarlyMsReal, item.KeysOnlyDelayMsReal), item.HitKeyUsage, ((item.KeysOnlyTailLiftMsReal > 0.0 || item.KeysOnlyTailLateMsReal > 0.0) ? new KeysOnlyTailLift(item.KeysOnlyTailLiftMsReal, RandomNumberGenerator.GetInt32(int.MaxValue), item.KeysOnlyTailLateMsReal) : null), (item.KeysOnlyHoldMsReal > 20.0) ? new KeysOnlyHold(item.KeysOnlyHoldMsReal, RandomNumberGenerator.GetInt32(int.MaxValue), item.KeysOnlyHoldPeakMsReal) : null, item.KeysOnlyManualSpinner, item.KeysOnlyFallbackMsReal, item.KeysOnlyFallbackMaxMsReal, RandomNumberGenerator.GetInt32(int.MaxValue));
							this.KeysPlanned?.Invoke(index, tapPlan);
							this.Status?.Invoke(targetedKeys ? $"仅按键 · 动态目标 {target:F1}% · 实际结果取决于你的移动" : "你来移动 · 软件按键 · 尽力命中");
						}
						else if (item.Control == ControlMode.AimOnly)
						{
							AimOnlyPlan aimOnlyPlan = await Task.Run(() => AimOnlyPlanner.Build(map, item.Mods, ct, metadata?.OriginalStars), ct);
							aimPlan = aimOnlyPlan;
							this.AimPlanned?.Invoke(index, aimPlan);
							this.Status?.Invoke("软件移动 · 你来按键 · 目标与估计不适用");
						}
						else if (software)
						{
							if (item.Mode == AimMode.Human && (!(metadata?.OriginalStars).HasValue || metadata.OriginalStars > 6.0))
							{
								this.Warning?.Invoke((!(metadata?.OriginalStars).HasValue) ? "原始星级未知，使用局部运动需求适配；不启用六星内滑条简化。" : ((metadata.OriginalStars > 6.0) ? "原始难度超过6★，人手轨迹可能不像人手" : "原始六星内使用自然滑条策略。"));
							}
							plan = await Task.Run(() => Planner.Build(map, item.Mods, profile2, item.TargetAccuracy, item.Mode, ct, metadata?.OriginalStars, item.HitKeyUsage), ct);
							currentPlan = plan;
							if (plan.Mode != item.Mode)
							{
								throw new IOException("规划模式与运行模式不一致，已阻止输入。");
							}
							this.Planned?.Invoke(index, plan);
							this.Status?.Invoke($"有效目标 {plan.TargetAccuracy:F2}%（用户设置 {item.TargetAccuracy:F2}%） · 规划估计 {plan.EstimatedAccuracy:F2}% · 本谱击打波动 {plan.EffectiveTimingSdMs:F1}ms");
							if (plan.AccuracyTargetLimited)
							{
								this.Status?.Invoke($"当前动作约束下，规划与目标相差 {Math.Abs(plan.EstimatedAccuracy - plan.TargetAccuracy):F2} 个百分点；本局实际结果可能偏离目标。");
							}
						}
						else
						{
							this.Monitoring?.Invoke(index, item.Mods);
							this.Status?.Invoke(ExecutionPolicy.Description(item.Mods) + "；不发送游玩光标或击打。");
						}
						Stage(PreparationStage.WaitingGame, "正在连接已运行的 osu!；请先进入单人选歌。");
						Process process = GameConnection.Require(GameProcessId, executable);
						try
						{
							nint window = GameConnection.Window(process, allowPending: true);
							GameConnection.RequirePermission(process);
							await Wait(() => client.Connected && client.Snapshot.State >= 0 && (item.Client == GameClientKind.Lazer || item.CustomHitKeys || (client.Snapshot.K1.Length > 0 && client.Snapshot.K2.Length > 0)), 15000, ct, "未读取到完整游戏状态。请检查 tosu 是否支持当前客户端。");
							if (client.Snapshot.State != 5)
							{
								throw new IOException("请先自行进入单人选歌；未发送导航或击打。");
							}
							ClientAdapters.For(item.Client).RequireSnapshot(client.Snapshot, software, playerScene: false, item.Control, item.CustomHitKeys);
							int? processId = client.Snapshot.ProcessId;
							if ((processId.HasValue && processId.GetValueOrDefault() != GameProcessId) || (item.Client == GameClientKind.Lazer && client.Snapshot.ProcessId != GameProcessId))
							{
								throw new IOException("状态服务连接的游戏进程不匹配，未发送输入。");
							}
							if (!DetectionPolicy.SameDirectory(Path.GetDirectoryName(executable), client.Snapshot.GameFolder))
							{
								throw new IOException("状态服务连接的游戏与选定实例不一致；未发送输入。");
							}
							lastLayoutDiagnostic = LayoutDiagnostic.Capture(client, WindowsDisplay.Observe(window), "before-foreground");
							AppLog.Info("display-layout", "Connected; restoring foreground before measuring fullscreen", lastLayoutDiagnostic);
							window = await GameWindowActivation.Acquire(() => GameConnection.Window(process, allowPending: true), WindowsDisplay.Observe, delegate(nint handle, bool restore)
							{
								if (restore)
								{
									Native.ShowWindow(handle, 9);
								}
								Native.SetForegroundWindow(handle);
							}, delegate(string message)
							{
								Stage(PreparationStage.WaitingFocus, message);
							}, ct);
							layoutReceivedAfter = Stopwatch.GetTimestamp();
							layoutSettingsAfter = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
							if (client.Snapshot.State != 5 || Stopwatch.GetElapsedTime(client.Snapshot.Received).TotalMilliseconds > 1000.0)
							{
								throw new IOException("选定实例未确认单人选歌，请检查游戏界面。");
							}
							if (software && item.Client != GameClientKind.Lazer)
							{
								window = (await WaitStableLayout(window, ct, () => GameConnection.Window(process))).Window;
							}
							using ImeSession ime = await Task.Run(() => new ImeSession(window), ct);
							navigationIme = ime;
							navigation = new NavigationInput(window, ime, null, null, delegate(string message)
							{
								this.Status?.Invoke(message);
							});
							await navigation.Prepare(ct);
							int[] array = new int[5] { 16, 17, 18, 91, 92 };
							for (int j = 0; j < array.Length; j++)
							{
								if (((uint)Native.GetAsyncKeyState(array[j]) & 0x8000u) != 0)
								{
									throw new IOException("请释放 Shift、Ctrl、Alt、Win 后重新运行。");
								}
							}
							await new GamePreparation(new NativeKeyboardLayouts(), delegate
							{
								GameSnapshot snapshot2 = client.Snapshot;
								return new PreparationFacts(client.Connected, client.Clock.SampleAgeMs < 250.0, snapshot2.Received != 0L && Stopwatch.GetElapsedTime(snapshot2.Received).TotalMilliseconds < 1000.0, snapshot2.State, snapshot2.LoginStatus, Native.GetForegroundWindow() == window)
								{
									Snapshot = snapshot2
								};
							}, Stage, () => (Native.GetAsyncKeyState(123) & 0x8000) != 0).WaitAsync(window, RequireOffline, 120000, ct);
							CheckSession(client.Snapshot);
							environmentKey = "";
							lead = 0.0;
							Stage(PreparationStage.Selecting, "准备完成，正在选图。");
							await Select(map, window, ct);
							Stage(PreparationStage.ConfirmingMods, "正在设置并核对 Mod。");
							await ApplyMods(item.Mods, window, ct);
							await Wait(() => ModRules.Normalize(client.Snapshot.Mods) == ModRules.Normalize(item.Mods), 2000, ct, "选歌界面的 Mod 未确认，已阻止开局。");
							client.Clock.Rate = ModRules.Rate(item.Mods);
							CheckSession(client.Snapshot);
							Stage(PreparationStage.Starting, "谱面、Mod、输入环境已确认，正在开局。");
							if (software && item.Client != GameClientKind.Lazer)
							{
								await WaitStableLayout(window, ct);
							}
							startSequence = client.Clock.Observe().Sequence;
							await Tap(13, window, ct);
							await Wait(() => client.Snapshot.State == 2, 15000, ct, "未进入游玩状态。");
							if (item.Client != GameClientKind.Lazer)
							{
								await Wait(() => ModRules.Normalize(client.Snapshot.Mods) == ModRules.Normalize(item.Mods), 1500, ct, "开局 Mod 状态未更新，已阻止击打。");
							}
							else
							{
								await WaitLazerScene(map, item, window, ct);
							}
							await Wait(() => client.Clock.SampleAgeMs < 250.0, 3000, ct, "游玩歌曲时钟尚未就绪，已阻止击打。");
							if (item.Client == GameClientKind.Stable)
							{
								this.Status?.Invoke("等待 stable 加载并确认当前局歌曲时钟推进；尚未发送游玩输入。");
								Stopwatch startupWatch = Stopwatch.StartNew();
								await StableClockStartup.Wait(map.Hash, item.Mods, GameProcessId.Value, startSequence, () => new StartupClockFrame(client.Clock.Observe(), client.Connected, client.Clock.SampleAgeMs, startupWatch.Elapsed.TotalMilliseconds), delegate
								{
									Focus(window);
									CheckSession(client.Snapshot);
									InputGuard.Heartbeat();
									if (((uint)Native.GetAsyncKeyState(123) & 0x8000u) != 0)
									{
										throw new OperationCanceledException("F12 stop during stable loading", ct);
									}
								}, ct);
							}
							if (!string.Equals(client.Snapshot.Hash, map.Hash, StringComparison.OrdinalIgnoreCase))
							{
								throw new InvalidOperationException("开局谱面校验不匹配，已停止输入。");
							}
							if (ModRules.Normalize(client.Snapshot.Mods) != ModRules.Normalize(item.Mods))
							{
								throw new InvalidOperationException("游戏内 Mod 与队列设置不匹配，已停止输入。");
							}
							await navigation.Prepare(ct);
							GameSnapshot handoff = client.Snapshot;
							CheckSession(handoff);
							if (handoff.State != 2 || !string.Equals(handoff.Hash, map.Hash, StringComparison.OrdinalIgnoreCase) || ModRules.Normalize(handoff.Mods) != ModRules.Normalize(item.Mods))
							{
								throw new IOException("开局输入确认期间谱面或 Mod 状态改变，未发送击打。");
							}
							if (software && item.Client == GameClientKind.Lazer && item.Control != ControlMode.KeysOnly)
							{
								await PrepareOpeningCursor(map, item, plan?.Profile ?? aimPlan.Profile, (item.Control == ControlMode.AimOnly) ? aimPlan.PerceivedTimes[0] : plan.PerceivedTimes[0], window, ct);
							}
							OverlayPhase = PlaybackPhase.WaitingClock;
							this.OverlayRunChanged?.Invoke(new OverlayRunContext(Guid.NewGuid(), map.Hash, item.Mods, item.Control, item.Mode, (!full) ? null : plan?.TargetAccuracy, (!full) ? null : plan?.EstimatedAccuracy, handoff.Received));
							Stage(PreparationStage.Playing, (item.Control == ControlMode.KeysOnly) ? "你来移动 · 软件按键" : ((item.Control == ControlMode.AimOnly) ? "软件移动 · 你来按键" : (software ? "启动准备完成，进入精确按键播放。" : ExecutionPolicy.Description(item.Mods))));
							this.Status?.Invoke($"正在执行 {index + 1}/{queue.Count}：{map.Title} · " + ((item.Control == ControlMode.KeysOnly) ? "仅按键" : ((item.Control == ControlMode.AimOnly) ? "仅瞄准" : (software ? item.Mode.ToString() : ExecutionPolicy.Description(item.Mods)))));
							if (item.Control == ControlMode.KeysOnly)
							{
								result = await PlayKeysOnly(tapPlan, item, window, ct);
								obtained = result;
								await Save(Details(Identity(result)), resultDirectory);
								saved = true;
								PublishFinished(index, Details(Identity(result)));
								await Tap(27, window, ct);
								await Wait(() => client.Snapshot.State == 5, 5000, ct, "未返回选歌。");
							}
							else if (item.Control == ControlMode.AimOnly)
							{
								result = await PlayAimOnly(aimPlan, item, window, ct);
								obtained = result;
								await Save(Details(Identity(result)), resultDirectory);
								saved = true;
								PublishFinished(index, Details(Identity(result)));
								await Tap(27, window, ct);
								await Wait(() => client.Snapshot.State == 5, 5000, ct, "未返回选歌。");
							}
							else if (!software)
							{
								result = await MonitorPassive(map, item, window, ct);
								obtained = result;
								await Save(Details(Identity(result)), resultDirectory);
								saved = true;
								PublishFinished(index, Details(Identity(result)));
								if (client.Snapshot.State == 7)
								{
									await Tap(27, window, ct);
									await Wait(() => client.Snapshot.State == 5, 5000, ct, "未返回选歌。");
								}
							}
							else
							{
								await Task.Factory.StartNew(delegate
								{
									Play(plan, window, ct, item);
								}, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default);
								Exception releaseFailure = ReleaseFailure;
								if (releaseFailure != null)
								{
									throw new IOException("按键释放未确认，队列已停止。", releaseFailure);
								}
								await Wait(() => client.Snapshot.State != 2 || (client.Snapshot.Failed && !item.Mods.HasFlag(Mods.NF)), 10000, ct, "等待成绩界面超时。");
								await Task.Delay(400, ct);
								GameSnapshot gameSnapshot = ((client.Snapshot.State != 7) ? client.Snapshot : (await ReadStableResult(map, plan.Mods, ct)));
								GameSnapshot snapshot = gameSnapshot;
								result = new RunResult(map.Display, map.Hash, (snapshot.State == 7) ? "完成" : (snapshot.Failed ? "失败" : "中止"), item.TargetAccuracy, plan.EstimatedAccuracy, (snapshot.State == 7 || snapshot.Failed) ? new double?(snapshot.Accuracy) : null, (snapshot.State == 7 || snapshot.Failed) ? new int?(snapshot.Misses) : null, DateTimeOffset.Now)
								{
									Client = item.Client,
									ClientVersion = snapshot.Lazer?.Version,
									ActualComponents = snapshot.Lazer?.Components,
									Completion = ((snapshot.State == 7) ? RunCompletion.SoftwareFinished : RunCompletion.Interrupted),
									ObservedResultMods = ((snapshot.State == 7) ? new int?((int)snapshot.Mods) : null),
									EffectiveTimingSdMs = plan.EffectiveTimingSdMs,
									EffectiveTimingBiasMs = plan.EffectiveTimingBiasMs,
									Mods = plan.Mods,
									PlanningJudgements = plan.AccuracyDetails,
									KeyIntervals = plan.KeyIntervals,
									TimingCandidates = plan.TimingCandidates,
									AccuracyLimitReasons = plan.AccuracyLimitReasons,
									ActualN300 = ((snapshot.State == 7 || snapshot.Failed) ? new int?(snapshot.N300) : null),
									ActualN100 = ((snapshot.State == 7 || snapshot.Failed) ? new int?(snapshot.N100) : null),
									ActualN50 = ((snapshot.State == 7 || snapshot.Failed) ? new int?(snapshot.N50) : null)
								};
								obtained = result;
								await Save(Details(Identity(result)), resultDirectory);
								saved = true;
								PublishFinished(index, Details(Identity(result)));
								if (snapshot.State == 7)
								{
									await Tap(27, window, ct);
									await Wait(() => client.Snapshot.State == 5, 5000, ct, "未返回选歌。");
								}
								else if (snapshot.Failed)
								{
									for (int i = 0; i < 3; i++)
									{
										if (client.Snapshot.State == 5)
										{
											break;
										}
										await Tap(27, window, ct);
										await Task.Delay(400, ct);
									}
									await Wait(() => client.Snapshot.State == 5, 3000, ct, "失败后无法返回选歌。");
								}
							}
						}
						finally
						{
							if (process != null)
							{
								((IDisposable)process).Dispose();
							}
						}
					}
					catch (OperationCanceledException ex3)
					{
						EmergencyRelease();
						result = (((object)obtained == null) ? new RunResult(Path.GetFileName(item.FilePath), "", "已停止", item.TargetAccuracy, 0.0, null, null, DateTimeOffset.Now, ex3.Message) : obtained with
						{
							Error = "队列已停止：" + ex3.Message
						});
						await SaveAfterFault(Details(Identity(result)), resultDirectory, ex3);
						PublishFinished(index, Details(Identity(result)));
						throw;
					}
					catch (Exception ex4)
					{
						EmergencyRelease();
						Stage(PreparationStage.NeedsAttention, ex4.Message);
						result = (((object)obtained == null) ? new RunResult(Path.GetFileName(item.FilePath), "", "停止：需要处理", item.TargetAccuracy, 0.0, null, null, DateTimeOffset.Now, ex4.Message) : obtained with
						{
							Error = "成绩取得后，队列推进停止：" + ex4.Message
						});
						await SaveAfterFault(Details(Identity(result)), resultDirectory, ex4);
						PublishFinished(index, Details(Identity(result)));
						throw;
					}
					finally
					{
						this.OverlayRunChanged?.Invoke(null);
						navigation = null;
						navigationIme = null;
					}
					if (!saved)
					{
						await Save(Details(Identity(result)), resultDirectory);
						PublishFinished(index, Details(Identity(result)));
					}
					if (full && item.Mode == AimMode.Mechanical && !result.Successful)
					{
						throw new IOException("机械模式未达到 98% 或未取得完整成绩，已停止该批队列。");
					}
					if (!result.Successful)
					{
						throw new IOException("当前项未完成，队列已停止；返回选歌后可重新运行。");
					}
				}
				result = null;
				RunResult Identity(RunResult r)
				{
					RunResult obj = r with
					{
						RequestedMods = original.Mods,
						Client = item.Client,
						ClientVersion = ((item.Client == GameClientKind.Lazer) ? "2026.1117.0" : null),
						Opening = Opening,
						OpeningDiagnostics = openingDiagnostics.ToArray(),
						SliderStrategies = (currentPlan?.SliderStrategies ?? Array.Empty<SliderStrategyDiagnostic>()),
						NavigationImeClosures = (navigationIme?.CloseCount ?? 0),
						DisplayDiagnostic = lastLayoutDiagnostic
					};
					Playfield playfield = preparedField;
					object display;
					if ((object)playfield != null)
					{
						ClientArea clientArea = playfield.Client;
						if ((object)clientArea != null)
						{
							DisplaySettings settings = playfield.Settings;
							if ((object)settings != null)
							{
								display = new DisplayLayout(clientArea, settings, playfield.Geometry, playfield.Source)
								{
									Output = playfield.Output
								};
								goto IL_0119;
							}
						}
					}
					display = null;
					goto IL_0119;
					IL_01a9:
					object styleVersion;
					obj.StyleVersion = (string?)styleVersion;
					obj.DiagnosticsTruncated = diagnosticsTruncated;
					obj.KeysOnlyTargetEnabled = targetedKeys;
					obj.KeysOnlyAccuracy = keysOnlyAccuracySummary;
					obj.KeysOnlyJitter = keysOnlyJitterSummary;
					obj.KeysOnlyDelayMsReal = ((item.Control == ControlMode.KeysOnly) ? new double?(item.KeysOnlyDelayMsReal) : null);
					obj.AccuracyPolicy = ((full || targetedKeys) ? AccuracyPolicy : null);
					obj.AccuracySeed = ((full || targetedKeys) ? new int?(seed) : null);
					obj.QueueItemId = item.Id;
					obj.UserFixedTarget = original.TargetAccuracy;
					obj.Adaptation = aimPlan?.Adaptation ?? currentPlan?.Adaptation;
					obj.Control = item.Control;
					obj.PreferredMode = item.Mode;
					obj.TapTargetCount = tapPlan?.Targets.Count;
					obj.PlannedMotionPeaks = aimPlan?.PlannedPeaks;
					obj.MotionLimits = aimPlan?.Limits ?? Array.Empty<MotionLimit>();
					obj.Mode = ((item.Control == ControlMode.FullAutomation) ? item.Mode : AimMode.Human);
					obj.OriginalStars = metadata?.OriginalStars;
					obj.StarSource = metadata?.StarSource;
					obj.StarDatabaseVersion = metadata?.DatabaseVersion;
					obj.ExpectedObjects = currentMap?.Objects.Count;
					obj.Map = currentMap?.Display ?? r.Map;
					obj.Hash = currentMap?.Hash ?? r.Hash;
					obj.Mods = item.Mods;
					double? estimatedAccuracy;
					if (!full)
					{
						estimatedAccuracy = null;
					}
					else
					{
						PlayPlan playPlan = currentPlan;
						estimatedAccuracy = (((object)playPlan != null) ? new double?(playPlan.EstimatedAccuracy) : r.EstimatedAccuracy);
					}
					obj.EstimatedAccuracy = estimatedAccuracy;
					obj.KeyIntervals = currentPlan?.KeyIntervals ?? r.KeyIntervals;
					obj.PlanningJudgements = currentPlan?.AccuracyDetails ?? r.PlanningJudgements;
					obj.TimingCandidates = currentPlan?.TimingCandidates ?? r.TimingCandidates;
					obj.AccuracyLimitReasons = currentPlan?.AccuracyLimitReasons ?? r.AccuracyLimitReasons;
					return obj;
					IL_0119:
					obj.Display = (DisplayLayout?)display;
					obj.IntroSkips = introSkips;
					if (item.Control == ControlMode.AimOnly || (full && item.Mode == AimMode.Human))
					{
						AimOnlyPlan aimOnlyPlan2 = aimPlan;
						if ((((object)aimOnlyPlan2 != null) ? new bool?(aimOnlyPlan2.Profile.SharedStyle) : currentPlan?.Profile.SharedStyle).GetValueOrDefault())
						{
							styleVersion = "shared-human-v1";
							goto IL_01a9;
						}
					}
					styleVersion = null;
					goto IL_01a9;
				}
			}
			this.Status?.Invoke("队列完成。");
		}
		finally
		{
			if (watchdog != null)
			{
				await watchdog.DisposeAsync();
			}
		}
	}

	private async Task<GameSnapshot> ReadStableResult(Beatmap map, Mods mods, CancellationToken ct)
	{
		Stopwatch watch = Stopwatch.StartNew();
		GameSnapshot prior = null;
		while (watch.ElapsedMilliseconds < 5000)
		{
			ct.ThrowIfCancellationRequested();
			GameSnapshot snapshot = client.Snapshot;
			RequireResultClient(map, snapshot, GameProcessId);
			if (!client.Connected || snapshot.State != 7 || !snapshot.Hash.Equals(map.Hash, StringComparison.OrdinalIgnoreCase) || Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds > 1000.0)
			{
				throw new IOException("成绩页身份或连接不匹配，未读取旧成绩。");
			}
			if (snapshot.Client == GameClientKind.Lazer && snapshot.Mods == Mods.None && mods != 0 && watch.ElapsedMilliseconds < 3000)
			{
				prior = null;
				await Task.Delay(50, ct);
				continue;
			}
			if (!ResultIdentity.Matches(snapshot, map.Hash, mods))
			{
				throw new IOException("成绩页 Mods 不匹配，未读取旧成绩。");
			}
			int num;
			if (snapshot.N300 + snapshot.N100 + snapshot.N50 + snapshot.Misses == map.Objects.Count)
			{
				if (snapshot.Client == GameClientKind.Lazer)
				{
					if (snapshot.JudgementsAvailable)
					{
						LazerTelemetry? lazer = snapshot.Lazer;
						num = (((object)lazer != null && (lazer.Components?.Available).GetValueOrDefault()) ? 1 : 0);
					}
					else
					{
						num = 0;
					}
				}
				else
				{
					num = 1;
				}
			}
			else
			{
				num = 0;
			}
			bool flag = (byte)num != 0;
			if (flag && (object)prior != null && snapshot.Received > prior.Received)
			{
				int n = snapshot.N300;
				int n2 = snapshot.N100;
				int n3 = snapshot.N50;
				int misses = snapshot.Misses;
				double accuracy = snapshot.Accuracy;
				LazerComponents lazerComponents = snapshot.Lazer?.Components;
				int n4 = prior.N300;
				int n5 = prior.N100;
				int n6 = prior.N50;
				int misses2 = prior.Misses;
				double accuracy2 = prior.Accuracy;
				LazerComponents lazerComponents2 = prior.Lazer?.Components;
				if (n == n4 && n2 == n5 && n3 == n6 && misses == misses2 && accuracy == accuracy2 && lazerComponents == lazerComponents2)
				{
					return snapshot;
				}
			}
			prior = (flag ? snapshot : null);
			await Task.Delay(100, ct);
		}
		throw new IOException("成绩判定未完整稳定，保留未验证状态。");
	}

	internal static void RequireResultClient(Beatmap map, GameSnapshot snapshot, int? processId)
	{
		if (map.Client == GameClientKind.Stable && snapshot.Client == GameClientKind.Lazer)
		{
			throw new IOException("成绩来源客户端改变，未读取旧成绩。");
		}
		if (map.Client != GameClientKind.Lazer)
		{
			return;
		}
		if (snapshot.Client == GameClientKind.Lazer)
		{
			int? processId2 = snapshot.ProcessId;
			if (processId2.HasValue && processId2.GetValueOrDefault() > 0 && snapshot.ProcessId == processId && !(snapshot.Lazer?.Version != "2026.1117.0"))
			{
				return;
			}
		}
		throw new IOException("成绩来源客户端、进程或版本改变，未读取旧成绩。");
	}

	private async Task Save(RunResult result, string directory)
	{
		SessionLog logger = AppLog.Current;
		if (logger != null)
		{
			await logger.FlushAsync();
			string directoryPath = logger.DirectoryPath;
			if (directoryPath != null)
			{
				directory = Path.Combine(directoryPath, "runs");
			}
		}
		await ResultStore.Save(result, directory, DetailedDiagnostics);
	}

	private async Task SaveAfterFault(RunResult result, string directory, Exception original)
	{
		lastLayoutDiagnostic = null;
		try
		{
			nint num = preparedField?.Window ?? 0;
			if (num == 0)
			{
				int? gameProcessId = GameProcessId;
				if (gameProcessId.HasValue)
				{
					int valueOrDefault = gameProcessId.GetValueOrDefault();
					using Process process = Process.GetProcessById(valueOrDefault);
					num = process.MainWindowHandle;
				}
			}
			if (num != 0)
			{
				lastLayoutDiagnostic = LayoutDiagnostic.Capture(client, WindowsDisplay.Observe(num), "fault-current");
			}
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
		{
			AppLog.Info("fault-layout", "Current target layout unavailable", new
			{
				Kind = ex.GetType().Name
			});
		}
		GameSnapshot snapshot = client.Snapshot;
		ClockObservation clockObservation = client.Clock.Observe();
		string id = AppLog.Fault(original, "queue", new
		{
			RunId = result.RunId,
			Hash = result.Hash,
			Control = result.Control,
			Mode = result.Mode,
			Mods = result.Mods,
			TargetAccuracy = result.TargetAccuracy,
			SentPresses = result.SentPresses,
			SentReleases = result.SentReleases,
			LastDispatchedObject = result.LastDispatchedObject,
			PlaybackLoop = result.PlaybackLoop,
			Display = lastLayoutDiagnostic,
			Current = new
			{
				State = snapshot.State,
				HpDepleted = snapshot.Failed,
				Paused = snapshot.Paused,
				NFEnabled = result.Mods.HasFlag(Mods.NF)
			},
			StateSources = new
			{
				Websocket = StateFacts(snapshot),
				Clock = StateFacts(clockObservation.Context),
				Sequence = clockObservation.Sequence,
				Raw = clockObservation.Raw
			},
			Skipped = result.SkippedKeys.Count,
			RecentClock = from c in result.ClockTrace.TakeLast(32)
				select new
				{
					Phase = c.Phase,
					Reason = c.Reason,
					Raw = c.Observation.Raw,
					Estimated = c.Observation.Estimated,
					Source = c.Observation.Source,
					HpDepleted = c.Observation.Context.Failed
				}
		});
		try
		{
			await Save(result, directory);
		}
		catch (Exception error)
		{
			AppLog.Fault(error, "result-save-after-fault", new
			{
				OriginalFaultId = id,
				RunId = result.RunId
			});
		}
		static object StateFacts(GameSnapshot s)
		{
			return new
			{
				State = s.State,
				Client = s.Client,
				ProcessId = s.ProcessId,
				Version = s.Lazer?.Version,
				Mode = s.Mode,
				NativeMode = s.Lazer?.NativeMode,
				Converted = s.Lazer?.Converted,
				PlayerActive = s.Lazer?.PlayerActive,
				SceneStatus = s.Lazer?.SceneStatus,
				Hash = s.Hash,
				Mods = s.Mods,
				LiveTime = s.LiveTime,
				Paused = s.Paused,
				Failed = s.Failed,
				AgeMs = Stopwatch.GetElapsedTime(s.Received).TotalMilliseconds
			};
		}
	}

	internal static void ValidateSettings(GameSnapshot settings, bool software = true, ControlMode control = ControlMode.FullAutomation, bool customKeys = false)
	{
		if (settings.State < 0 || (!customKeys && (settings.K1.Length == 0 || settings.K2.Length == 0)) || settings.Mode < 0 || settings.Received == 0L)
		{
			throw new IOException("游戏状态或按键设置尚未读取完整，已阻止输入。");
		}
		if (settings.Mode != 0)
		{
			throw new NotSupportedException("当前版本只支持 osu! standard。");
		}
		if (software && !settings.MouseSettingsAvailable)
		{
			throw new IOException("tosu 未读到完整鼠标设置；请检查状态服务版本与读取能力，无法确认 Raw Input 或灵敏度。");
		}
		if (software && (settings.RawInput || !double.IsFinite(settings.Sensitivity) || Math.Abs(settings.Sensitivity - 1.0) > 0.001))
		{
			throw new NotSupportedException(PointerGuidance.Settings(settings, control) + "；请在 osu! 设置中调整。");
		}
	}

	private void CheckSession(GameSnapshot state)
	{
		GameClientKind? gameClientKind = frozenClient;
		if (gameClientKind.HasValue)
		{
			GameClientKind valueOrDefault = gameClientKind.GetValueOrDefault();
			if (state.Client != valueOrDefault)
			{
				throw new IOException("运行期间客户端类型改变，输入停止。");
			}
		}
		if (state.Client == GameClientKind.Lazer && (state.ProcessId != GameProcessId || state.Lazer?.Version != "2026.1117.0"))
		{
			throw new IOException("lazer 状态服务连接的进程改变，输入停止。");
		}
		if (!SessionAccess.Allows(state, RequireOffline))
		{
			throw new InvalidOperationException(SessionAccess.BlockReason(state, RequireOffline));
		}
	}

	private static void Focus(nint window)
	{
		if (Native.GetForegroundWindow() != window)
		{
			throw new InputFocusLostException();
		}
	}

	private Task Tap(ushort key, nint window, CancellationToken ct)
	{
		Focus(window);
		return (navigation ?? throw new InvalidOperationException("菜单输入会话尚未准备。")).Tap(key, ct);
	}

	private Task Chord(ushort modifier, ushort key, nint window, CancellationToken ct)
	{
		Focus(window);
		return (navigation ?? throw new InvalidOperationException("菜单输入会话尚未准备。")).Chord(modifier, key, ct);
	}

	private static async Task Wait(Func<bool> condition, int milliseconds, CancellationToken ct, string error)
	{
		Stopwatch watch = Stopwatch.StartNew();
		while (!condition())
		{
			ct.ThrowIfCancellationRequested();
			if (watch.ElapsedMilliseconds > milliseconds)
			{
				throw new TimeoutException(error);
			}
			await Task.Delay(25, ct);
		}
	}
}
