using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Autosu.Core;
using Microsoft.Win32;

namespace Autosu.Desktop;

internal sealed class MainWindow : Window
{
	private readonly DispatcherTimer autoDetection = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2.0)
	};

	private bool detecting;

	private readonly ServiceRetryGate serviceRetry = new ServiceRetryGate();

	private string? scannedSongs;

	private bool nativeMoveSize;

	private int moveSessions;

	private HwndSource? chromeSource;

	private readonly DispatcherTimer movePulse = new DispatcherTimer(DispatcherPriority.Background)
	{
		Interval = TimeSpan.FromMilliseconds(16.0)
	};

	private long moveLastPulse;

	private double moveMaxIntervalMs;

	private readonly CheckBox uiAnimations = new CheckBox
	{
		Content = "界面动效",
		Margin = new Thickness(0.0, 8.0, 0.0, 8.0),
		ToolTip = "软件独立控制，不修改 Windows 设置；播放时暂停装饰动画。"
	};

	private readonly CheckBox randomAccuracy = new CheckBox
	{
		Content = "每首随机准确度",
		Margin = new Thickness(0.0, 5.0, 10.0, 5.0)
	};

	private readonly TextBox keysOnlyDelay = Entry("10");

	private readonly TextBlock keysOnlyDelayError = Label("", 11.0);

	private readonly TabItem keysOnlyDelayTab = new TabItem
	{
		Header = "按键"
	};

	private double validKeysOnlyDelayMs = 10.0;

	private double validKeysOnlyEarlyMs;

	private double defaultKeysOnlyFallbackMs;

	private readonly TextBox keysOnlyFallback = Entry("0");

	private readonly TextBlock keysOnlyFallbackError = Label("", 11.0);

	private double defaultKeysOnlyFallbackMaxMs;

	private readonly TextBox keysOnlyFallbackMax = Entry("0");

	private KeysOnlyJitterDirection defaultKeysOnlyDirection;

	private readonly ComboBox keysOnlyDirectionChoice = new ComboBox
	{
		FontSize = 11.0,
		Width = 190.0,
		HorizontalAlignment = HorizontalAlignment.Left,
		Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
		ToolTip = "延后：光标到位后再等 0～X 毫秒。提前：以音符时间为基准提前 0～X 毫秒按下；光标没到位时仍按到位的那一刻按下。前后都有：每次按下随机选一边，同一局里既有提前也有延后。"
	};

	private KeysOnlyJitterShape defaultKeysOnlyShape = KeysOnlyJitterShape.Triangular;

	private double defaultKeysOnlyPeakMs;

	private readonly TextBox keysOnlyPeak = Entry("0");

	private readonly TextBlock keysOnlyPeakError = Label("", 11.0);

	private double defaultKeysOnlyTailLiftMs;

	private readonly TextBox keysOnlyTailLift = Entry("0");

	private readonly TextBlock keysOnlyTailLiftError = Label("", 11.0);

	private double defaultKeysOnlyEarlyMs;

	private readonly TextBox keysOnlyEarly = Entry("0");

	private readonly TextBlock keysOnlyEarlyError = Label("", 11.0);

	private double defaultKeysOnlyTailLateMs;

	private readonly TextBox keysOnlyTailLate = Entry("0");

	private readonly TextBlock keysOnlyTailLateError = Label("", 11.0);

	private double defaultKeysOnlyHoldMs = 55.0;

	private readonly TextBox keysOnlyHold = Entry("55");

	private double defaultKeysOnlyHoldPeakMs = 20.0;

	private readonly TextBox keysOnlyHoldPeak = Entry("20");

	private readonly TextBlock keysOnlyHoldError = Label("", 11.0);

	private bool defaultKeysOnlyManualSpinner;

	private readonly CheckBox keysOnlyManualSpinner = new CheckBox
	{
		Content = "转盘自己按住（软件不按）",
		FontSize = 11.0,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(0.0, 6.0, 0.0, 4.0),
		ToolTip = "开启后软件完全不参与转盘：不按下、也不保持。转盘分数取决于你自己按住并转动。"
	};

	private readonly ComboBox keysOnlyShapeChoice = new ComboBox
	{
		FontSize = 11.0,
		Width = 190.0,
		HorizontalAlignment = HorizontalAlignment.Left,
		Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
		ToolTip = "均匀：区间内每次等概率。三角：在峰值处最高，向两端线性递减；配合“前后都有”可以让提前和延后都出现，只是越偏越少。"
	};

	private HitKeyUsage defaultHitKeyUsage;

	private bool customHitKeys;

	private readonly ComboBox hitKeyUsageChoice = new ComboBox
	{
		FontSize = 11.0,
		Width = 190.0,
		HorizontalAlignment = HorizontalAlignment.Left,
		ToolTip = "交替：两次击打轮流用两个键。只用一只键：长滑条需要提前松手，可能漏掉滑条尾，实际准确度会下降。"
	};

	private readonly CheckBox customHitKeyToggle = new CheckBox
	{
		Content = "自定义按键",
		FontSize = 11.0,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(0.0, 6.0, 8.0, 4.0),
		ToolTip = "只改变软件发出的键，不改游戏设置。填的键必须是游戏里绑定的键，否则按下无效。"
	};

	private readonly TextBox hitKeyFirst = Entry("Z");

	private readonly TextBox hitKeySecond = Entry("X");

	private readonly TextBlock hitKeyStatus = Label("", 11.0);

	private readonly CheckBox keysOnlyTarget = new CheckBox
	{
		Content = "动态目标",
		FontSize = 11.0,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(0.0, 0.0, 8.0, 6.0),
		Visibility = Visibility.Collapsed,
		ToolTip = "仅按键目标准确度：关闭时尽力命中；开启后按实际判定调整，仍取决于你的移动，不保证锁定准确度。"
	};

	private readonly TextBlock fixedAccuracyLabel = Label("固定目标 %", 12.0);

	private readonly ColumnDefinition fixedAccuracyColumn = new ColumnDefinition
	{
		Width = new GridLength(86.0)
	};

	private readonly TextBox accuracyMin = Entry("85");

	private readonly TextBox accuracyMax = Entry("95");

	private readonly TextBlock rangeError = Label("", 12.0);

	private readonly TextBlock checks = Label("尚未检查环境");

	private CancellationTokenSource? scanCancellation;

	private AccuracyPolicy validAccuracyPolicy = new AccuracyPolicy();

	private readonly TextBlock playbackHeading = Label("\ud83c\udfa7 播放队列", 17.0);

	private Button? runButton;

	private readonly TabControl settingsTabs = new TabControl
	{
		SelectedIndex = 0,
		Margin = new Thickness(0.0, 3.0, 0.0, 4.0)
	};

	private int? explicitlySelectedGame;

	private readonly ComboBox gameInstances = new ComboBox
	{
		DisplayMemberPath = "Display",
		Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
	};

	private readonly CheckBox diagnosticToggle = new CheckBox
	{
		Content = "本机详细诊断（默认关闭）",
		Margin = new Thickness(0.0, 8.0, 0.0, 8.0)
	};

	private LibraryFilter filter = new LibraryFilter();

	private bool scanning;

	private bool restoringFilter;

	private readonly ModSelector modSelector = new ModSelector();

	private readonly Dictionary<string, (TextBox Low, TextBox High)> ranges = new Dictionary<string, (TextBox, TextBox)>();

	private readonly CheckBox unknown = new CheckBox
	{
		Content = "包含未知数据",
		Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
	};

	private readonly ComboBox sort = new ComboBox
	{
		Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
	};

	private readonly TextBlock filterStatus = Label("全部谱面", 12.0);

	private readonly TextBlock filterError = Label("", 12.0);

	private readonly TextBlock logLocation = Label("日志尚未初始化", 12.0);

	private readonly ObservableCollection<LibraryEntry> library = new ObservableCollection<LibraryEntry>();

	private readonly ObservableCollection<QueueItem> queue = new ObservableCollection<QueueItem>();

	private readonly DataGrid libraryGrid = Table();

	private readonly DataGrid queueGrid = Table();

	private readonly TextBox search = Entry("");

	private readonly TextBox target = Entry("85");

	private readonly TextBox mods = Entry("NF");

	private readonly TextBox osuPath;

	private readonly TextBox songsPath;

	private readonly TextBox port;

	private readonly TextBox precisePoll;

	private readonly TextBox log = new TextBox
	{
		IsReadOnly = true,
		TextWrapping = TextWrapping.Wrap,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		Background = Brushes.Transparent,
		BorderThickness = new Thickness(0.0),
		FontFamily = new FontFamily("Consolas"),
		FontSize = 12.0
	};

	private readonly TextBlock state = Label("待扫描谱面");

	private readonly TextBlock estimate = Label("共享人手风格 · 按谱面难度自适应。");

	private readonly TosuClient client = new TosuClient();

	private readonly QueueRunner runner;

	private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

	private CancellationTokenSource? execution;

	private Task? keyMonitor;

	private IReadOnlyList<QueueItem?> activeRows = Array.Empty<QueueItem>();

	private readonly List<Control> editingControls = new List<Control>();

	private readonly HumanProfile profile = new HumanProfile();

	private LocalSettings settings;

	private readonly TextBlock preparationSummary = Label("启动准备：请先自行进入单人选歌。", 14.0);

	private readonly CheckBox offlineOnly = new CheckBox
	{
		Content = "仅离线运行",
		Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
	};

	private readonly bool rendering;

	private readonly CheckBox pause = new CheckBox
	{
		Content = "本张结束后暂停队列",
		Margin = new Thickness(4.0, 8.0, 4.0, 8.0)
	};

	private volatile bool hotkeyReady;

	private static readonly Brush Ink = FrozenBrush(24, 63, 50);

	private static readonly Brush Accent = FrozenBrush(33, 118, 80);

	private GameClientKind workspaceClient = GameClientKind.Stable;

	private bool restoringWorkspace;

	private bool workspaceDirty;

	private readonly NoticeCenter notices = new NoticeCenter();

	private readonly StackPanel noticeHost = new StackPanel
	{
		HorizontalAlignment = HorizontalAlignment.Center,
		VerticalAlignment = VerticalAlignment.Top,
		MaxWidth = 470.0,
		Margin = new Thickness(16.0, 12.0, 16.0, 0.0)
	};

	private readonly DispatcherTimer noticeTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(100.0)
	};

	private long noticeAt;

	private readonly CheckBox autoSkipIntro = new CheckBox
	{
		Content = "自动跳过前奏",
		IsChecked = false,
		Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
		ToolTip = "整队适用；安全余量充分时仅尝试一次 Space。"
	};

	private readonly CheckBox humanWander = new CheckBox
	{
		Content = "开局缓慢游移",
		IsChecked = true,
		Margin = new Thickness(0.0, 4.0, 0.0, 8.0),
		ToolTip = "仅人手模式；从实际光标小幅游移，不预瞄首物件。"
	};

	private readonly DispatcherTimer overlayTimer = new DispatcherTimer(DispatcherPriority.Background)
	{
		Interval = TimeSpan.FromMilliseconds(100.0)
	};

	private readonly OverlayState overlayState = new OverlayState();

	private readonly OverlayHotkey overlayHotkey = new OverlayHotkey();

	private OverlayWindow? overlayWindow;

	private OverlayRunContext? overlayRun;

	private bool overlayFailed;

	private OverlayStatus overlayStatus = new OverlayStatus("待机", "等待运行队列", OverlayTone.Neutral);

	private int overlayItemIndex;

	private int overlayItemCount;

	private readonly CheckBox overlayEnabled = new CheckBox
	{
		Content = "游戏内悬浮层",
		Margin = new Thickness(0.0, 8.0, 12.0, 6.0)
	};

	private readonly ComboBox overlayPosition = new ComboBox
	{
		Width = 110.0,
		Margin = new Thickness(0.0, 4.0, 0.0, 6.0)
	};

	private readonly TextBlock overlayHint = Label("仅游玩中按 Del 隐藏／显示；选歌时使用此处按钮。", 12.0);

	private AimMode defaultMode;

	private ControlMode defaultControl;

	private readonly ComboBox controlChoice = new ComboBox
	{
		FontSize = 12.0,
		MinHeight = 28.0,
		ToolTip = "整队共用；仅按键时你移动鼠标，无需手动混按击打键"
	};

	private string defaultTarget = "85";

	private bool syncingPanel;

	private readonly TextBlock editScope = Label("新增默认值", 12.0);

	private readonly TextBlock modeHint = Label("", 12.0);

	private readonly CheckBox mechanical = new CheckBox
	{
		Content = "机械模式 · 精确瞄准与击打",
		FontSize = 14.0,
		FontWeight = FontWeights.Bold,
		Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54)),
		IsThreeState = false,
		IsChecked = false
	};

	private readonly Grid mechanicalSurface = new Grid
	{
		ClipToBounds = true
	};

	private static readonly Brush MutedInk = FrozenBrush(79, 106, 93);

	private static readonly Brush OfficialInk = FrozenBrush(33, 118, 80);

	private static readonly Brush WarningInk = FrozenBrush(163, 61, 54);

	internal const string AuthorPage = "https://github.com/OopsDanger";

	private readonly TextBlock headerMark = new TextBlock
	{
		Text = "正在校验发行方…",
		FontSize = 11.0,
		FontWeight = FontWeights.Bold,
		FontStyle = FontStyles.Italic,
		TextDecorations = TextDecorations.Underline,
		Foreground = WarningInk,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(0.0)
	};

	private readonly TextBlock greeting = new TextBlock
	{
		FontSize = 24.0,
		FontWeight = FontWeights.SemiBold,
		TextTrimming = TextTrimming.CharacterEllipsis,
		Foreground = Ink
	};

	private readonly TextBlock welcomeLine = new TextBlock
	{
		FontSize = 12.0,
		Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93)),
		Margin = new Thickness(0.0, 5.0, 0.0, 0.0),
		TextTrimming = TextTrimming.CharacterEllipsis
	};

	private readonly Random welcomeRandom = new Random();

	private int lastGreeting = -1;

	private int lastLine = -1;

	private bool compactLayout;

	private Border? workspaceSurface;

	private string backdropSource = "Opaque fallback";

	private bool backdropReady;

	private void StartAutoDetection()
	{
		autoDetection.Tick += async delegate
		{
			await Guard(AutoDetect);
		};
		autoDetection.Start();
	}

	private async Task AutoDetect()
	{
		if (workspaceDirty && !rendering && !nativeMoveSize)
		{
			SaveWorkspaceAfterResult();
		}
		if (rendering || detecting || scanning || execution != null || nativeMoveSize)
		{
			return;
		}
		detecting = true;
		try
		{
			(RunningGame[], int?) tuple = await Task.Run(delegate
			{
				RunningGame[] array = GameConnection.List();
				int? item3 = null;
				nint foregroundWindow = Native.GetForegroundWindow();
				RunningGame[] array2 = array;
				foreach (RunningGame runningGame in array2)
				{
					try
					{
						using Process process = Process.GetProcessById(runningGame.Id);
						if (process.MainWindowHandle == foregroundWindow)
						{
							item3 = runningGame.Id;
						}
					}
					catch (Exception ex) when (((ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) ? 1 : 0) != 0)
					{
					}
				}
				return (Games: array, Foreground: item3);
			}, lifetime.Token);
			if (nativeMoveSize || execution != null || lifetime.IsCancellationRequested)
			{
				return;
			}
			RunningGame[] item = tuple.Item1;
			int? item2 = tuple.Item2;
			RunningGame chosen = item.FirstOrDefault((RunningGame g) => g.Id == explicitlySelectedGame) ?? item.FirstOrDefault((RunningGame g) => g.Id == client.Snapshot.ProcessId) ?? DetectionPolicy.Choose(item, client.Snapshot.GameFolder, item2, runner.GameProcessId);
			gameInstances.SelectionChanged -= OnGameSelection;
			if (!(gameInstances.ItemsSource is RunningGame[] first) || !first.SequenceEqual(item))
			{
				gameInstances.ItemsSource = item;
			}
			if (!object.Equals(gameInstances.SelectedItem, chosen))
			{
				gameInstances.SelectedItem = chosen;
			}
			gameInstances.Visibility = ((item.Length <= 1 || (object)chosen != null) ? Visibility.Collapsed : Visibility.Visible);
			gameInstances.SelectionChanged -= OnGameSelection;
			gameInstances.SelectionChanged += OnGameSelection;
			OnGameSelection(null, null);
			if ((object)chosen == null)
			{
				runner.EmergencyRelease();
				state.Text = ((item.Length == 0) ? (GameConnection.LastProbeIssue ?? "等待 osu!：请自行启动并进入选歌。") : "多个游戏实例无法确定，请在路径与状态中选择。");
				return;
			}
			if (!client.Connected || client.Snapshot.ProcessId != chosen.Id)
			{
				goto IL_0365;
			}
			if (client.Snapshot.Client == GameClientKind.Lazer)
			{
				LazerTelemetry? lazer = client.Snapshot.Lazer;
				if ((object)lazer == null || (lazer.Navigation?.Schema).GetValueOrDefault() != 1)
				{
					goto IL_0365;
				}
			}
			if (client.Snapshot.Client != GameClientKind.Lazer)
			{
				DisplaySettings display = client.Snapshot.Display;
				if ((object)display == null || display.Schema != 1 || display.ReadAt <= 0)
				{
					goto IL_0365;
				}
			}
			goto IL_042e;
			IL_042e:
			if (nativeMoveSize || execution != null || lifetime.IsCancellationRequested || !DetectionPolicy.SameDirectory(System.IO.Path.GetDirectoryName(chosen.Path), client.Snapshot.GameFolder))
			{
				return;
			}
			GameClientKind gameClientKind = client.Snapshot.Client;
			if ((uint)(gameClientKind - 1) > 1u)
			{
				state.Text = "等待确认 stable／lazer 客户端。";
				return;
			}
			if (workspaceClient != gameClientKind)
			{
				SaveWorkspace();
				queue.Clear();
				library.Clear();
				workspaceClient = gameClientKind;
				settings = settings with
				{
					Client = gameClientKind
				};
				modSelector.SetClient(gameClientKind);
				RestoreWorkspace();
				WriteJson("settings.json", settings);
				scannedSongs = null;
				Write("已切换到 " + gameClientKind.ToString() + "；使用独立谱面索引与队列，未自动运行。");
			}
			string songs = DetectionPolicy.Songs(chosen, client.Snapshot.GameFolder, client.Snapshot.SongsFolder, Directory.Exists);
			if (songs == null && Directory.Exists(songsPath.Text))
			{
				songs = songsPath.Text;
			}
			if (songs == null)
			{
				state.Text = "已识别游戏，未找到 Songs；可在路径与状态中手动选择。";
				return;
			}
			osuPath.Text = chosen.Path;
			songsPath.Text = songs;
			settings = settings with
			{
				OsuExecutable = chosen.Path,
				Songs = songs,
				Client = gameClientKind
			};
			WriteJson("settings.json", settings);
			if (!DetectionPolicy.SameDirectory(scannedSongs, songs))
			{
				await Scan();
				scannedSongs = songs;
			}
			return;
			IL_0365:
			double now = Environment.TickCount64;
			if (!serviceRetry.CanAttempt(now, File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "vendor", "tosu", "tosu.exe"))))
			{
				return;
			}
			try
			{
				await StartService();
				serviceRetry.Reset();
			}
			catch (Exception error)
			{
				serviceRetry.Failed(error, now);
				throw;
			}
			goto IL_042e;
		}
		finally
		{
			detecting = false;
		}
	}

	private void ConfigureChrome()
	{
		base.WindowStyle = WindowStyle.None;
		base.ResizeMode = ResizeMode.CanResize;
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 72.0,
			ResizeBorderThickness = new Thickness(6.0),
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		movePulse.Tick += delegate
		{
			long timestamp = Stopwatch.GetTimestamp();
			moveMaxIntervalMs = Math.Max(moveMaxIntervalMs, Stopwatch.GetElapsedTime(moveLastPulse, timestamp).TotalMilliseconds);
			moveLastPulse = timestamp;
		};
		base.SourceInitialized += delegate
		{
			chromeSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
			chromeSource?.AddHook(ChromeMessage);
		};
		base.Closed += delegate
		{
			movePulse.Stop();
			chromeSource?.RemoveHook(ChromeMessage);
		};
	}

	private nint ChromeMessage(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
	{
		switch (message)
		{
		case 561:
			SetNativeMoveSize(active: true);
			break;
		case 562:
			SetNativeMoveSize(active: false);
			break;
		case 798:
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				backdropReady = false;
				RefreshVisualPreferences();
			});
			break;
		}
		return 0;
	}

	private void SetNativeMoveSize(bool active)
	{
		if (nativeMoveSize != active)
		{
			nativeMoveSize = active;
			if (active)
			{
				moveSessions++;
				moveMaxIntervalMs = 0.0;
				moveLastPulse = Stopwatch.GetTimestamp();
				movePulse.Start();
				UiMotion.SetEnabled(this, value: false);
			}
			else
			{
				movePulse.Stop();
				UiMotion.SetEnabled(this, UiMotion.Allows(settings.UiAnimations, rendering, execution != null, SystemParameters.HighContrast));
			}
		}
	}

	private void ToggleMaximize()
	{
		if (base.WindowState == WindowState.Maximized)
		{
			SystemCommands.RestoreWindow(this);
		}
		else
		{
			SystemCommands.MaximizeWindow(this);
		}
	}

	private UIElement WindowDots()
	{
		return new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(12.0, 0.0, 0.0, 8.0),
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)Dot("#FF5F57", "关闭", base.Close),
				(UIElement)Dot("#FEBC2E", "最小化", delegate
				{
					SystemCommands.MinimizeWindow(this);
				}),
				(UIElement)Dot("#28C840", "最大化 / 还原", ToggleMaximize)
			}
		};
		static Button Dot(string color, string name, Action action)
		{
			Action action2 = action;
			FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Ellipse));
			frameworkElementFactory.SetValue(Shape.FillProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)));
			frameworkElementFactory.SetValue(FrameworkElement.WidthProperty, 16.0);
			frameworkElementFactory.SetValue(FrameworkElement.HeightProperty, 16.0);
			FrameworkElementFactory frameworkElementFactory2 = new FrameworkElementFactory(typeof(Border))
			{
				Name = "focusRing"
			};
			frameworkElementFactory2.SetValue(FrameworkElement.WidthProperty, 26.0);
			frameworkElementFactory2.SetValue(FrameworkElement.HeightProperty, 26.0);
			frameworkElementFactory2.SetValue(Border.CornerRadiusProperty, new CornerRadius(13.0));
			frameworkElementFactory2.SetValue(Border.BorderThicknessProperty, new Thickness(2.0));
			frameworkElementFactory2.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
			frameworkElementFactory2.AppendChild(frameworkElementFactory);
			FrameworkElementFactory frameworkElementFactory3 = new FrameworkElementFactory(typeof(Grid));
			frameworkElementFactory3.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
			frameworkElementFactory3.AppendChild(frameworkElementFactory2);
			ControlTemplate controlTemplate = new ControlTemplate(typeof(Button))
			{
				VisualTree = frameworkElementFactory3
			};
			Trigger trigger = new Trigger
			{
				Property = UIElement.IsKeyboardFocusedProperty,
				Value = true
			};
			trigger.Setters.Add(new Setter(Border.BorderBrushProperty, Ink, "focusRing"));
			controlTemplate.Triggers.Add(trigger);
			Button obj = new Button
			{
				Width = 36.0,
				Height = 36.0,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				Padding = new Thickness(0.0),
				ToolTip = name,
				Cursor = Cursors.Hand,
				Template = controlTemplate
			};
			AutomationProperties.SetName(obj, name);
			WindowChrome.SetIsHitTestVisibleInChrome(obj, hitTestVisible: true);
			obj.Click += delegate
			{
				action2();
			};
			return obj;
		}
	}

	private AccuracyPolicy ReadAccuracyPolicy()
	{
		bool valueOrDefault = randomAccuracy.IsChecked.GetValueOrDefault();
		try
		{
			AccuracyPolicy accuracyPolicy = new AccuracyPolicy(valueOrDefault, Number(accuracyMin, 0.0, 100.0), Number(accuracyMax, 0.0, 100.0));
			accuracyPolicy.Validate();
			validAccuracyPolicy = accuracyPolicy;
			return accuracyPolicy;
		}
		catch (ArgumentException) when (!valueOrDefault || !NeedsAccuracyPolicy())
		{
			return validAccuracyPolicy with
			{
				Randomize = valueOrDefault
			};
		}
	}

	private void AccuracyChanged()
	{
		if (syncingPanel)
		{
			return;
		}
		try
		{
			ReadAccuracyPolicy();
			rangeError.Text = "";
			foreach (QueueItem item in queue.Where((QueueItem q) => q.SoftwareControlled))
			{
				item.Estimate = "待规划";
				if (!item.Completed)
				{
					item.RunTarget = null;
				}
			}
			if (!rendering)
			{
				SaveWorkspace();
			}
		}
		catch (ArgumentException ex)
		{
			rangeError.Text = ex.Message;
		}
		SyncQueuePanel();
	}

	private double ReadKeysOnlyDelay()
	{
		return validKeysOnlyDelayMs = Number(keysOnlyDelay, 0.0, 1000.0);
	}

	private double ReadKeysOnlyEarly()
	{
		return validKeysOnlyEarlyMs = Number(keysOnlyEarly, 0.0, 1000.0);
	}

	private bool ReadKeysOnlyTailLate(out double value)
	{
		return ReadMilliseconds(keysOnlyTailLate, out value);
	}

	private bool ReadKeysOnlyEarlyInput(out double value)
	{
		return ReadMilliseconds(keysOnlyEarly, out value);
	}

	private static bool ReadMilliseconds(TextBox box, out double value)
	{
		value = 0.0;
		if (!double.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
		{
			return false;
		}
		return double.IsFinite(value) && value >= 0.0 && value <= 1000.0;
	}

	private void HitKeyCustomToggled()
	{
		if (syncingPanel || restoringWorkspace || execution != null)
		{
			SyncHitKeyPanel();
			return;
		}
		bool valueOrDefault = customHitKeyToggle.IsChecked.GetValueOrDefault();
		if (valueOrDefault && !customHitKeys)
		{
			GameSnapshot snapshot = client.Snapshot;
			if (snapshot.K1.Length > 0)
			{
				hitKeyFirst.Text = snapshot.K1;
			}
			if (snapshot.K2.Length > 0)
			{
				hitKeySecond.Text = snapshot.K2;
			}
		}
		customHitKeys = valueOrDefault;
		ApplyHitKeyChange();
	}

	private void ApplyHitKeyChange()
	{
		SyncHitKeyPanel();
		foreach (QueueItem item in queue)
		{
			item.HitKeyUsage = defaultHitKeyUsage;
			item.CustomHitKeys = customHitKeys;
			item.HitKeyFirst = hitKeyFirst.Text.Trim();
			item.HitKeySecond = hitKeySecond.Text.Trim();
			if (item.SoftwareControlled)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
				item.Estimate = ((item.Control == ControlMode.KeysOnly) ? "不适用" : "待规划");
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
		SyncQueuePanel();
	}

	private void SyncHitKeyPanel()
	{
		bool flag = customHitKeyToggle.IsChecked.GetValueOrDefault() && customHitKeys;
		hitKeyFirst.IsEnabled = flag;
		hitKeySecond.IsEnabled = flag;
		GameSnapshot snapshot = client.Snapshot;
		string text = ((snapshot.K1.Length == 0 || snapshot.K2.Length == 0) ? "尚未读到游戏键位" : (snapshot.K1.Equals(snapshot.K2, StringComparison.OrdinalIgnoreCase) ? ("游戏里两个键都是 " + snapshot.K1 + "，将只使用第一个键") : ("游戏键位：" + snapshot.K1 + " / " + snapshot.K2)));
		hitKeyStatus.Text = (flag ? ("只改软件发出的键。确认游戏里绑的是这两个键，否则按下无效。" + Environment.NewLine + text) : (text + "。" + Environment.NewLine + "交替或只用一只键都跟随游戏设置。"));
	}

	private UIElement KeysOnlyDelayControls()
	{
		StackPanel stackPanel = new StackPanel();
		hitKeyUsageChoice.Items.Clear();
		hitKeyUsageChoice.Items.Add("交替使用两个键");
		hitKeyUsageChoice.Items.Add("只用第一个键");
		hitKeyUsageChoice.Items.Add("只用第二个键");
		hitKeyUsageChoice.SelectedIndex = (int)defaultHitKeyUsage;
		AutomationProperties.SetName(hitKeyUsageChoice, "击打键用法");
		hitKeyUsageChoice.SelectionChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				defaultHitKeyUsage = (HitKeyUsage)Math.Max(0, hitKeyUsageChoice.SelectedIndex);
				ApplyHitKeyChange();
			}
		};
		WrapPanel wrapPanel = new WrapPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
		hitKeyUsageChoice.Margin = new Thickness(0.0, 0.0, 8.0, 4.0);
		hitKeyUsageChoice.VerticalAlignment = VerticalAlignment.Center;
		wrapPanel.Children.Add(hitKeyUsageChoice);
		AutomationProperties.SetName(customHitKeyToggle, "自定义击打键");
		customHitKeyToggle.Checked += delegate
		{
			HitKeyCustomToggled();
		};
		customHitKeyToggle.Unchecked += delegate
		{
			HitKeyCustomToggled();
		};
		customHitKeyToggle.Margin = new Thickness(0.0, 0.0, 8.0, 4.0);
		customHitKeyToggle.VerticalAlignment = VerticalAlignment.Center;
		wrapPanel.Children.Add(customHitKeyToggle);
		stackPanel.Children.Add(wrapPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
		stackPanel2.Children.Add(Label("第一个键", 11.0));
		hitKeyFirst.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		hitKeyFirst.Width = 64.0;
		hitKeyFirst.VerticalAlignment = VerticalAlignment.Center;
		hitKeyFirst.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel2.Children.Add(hitKeyFirst);
		stackPanel2.Children.Add(Label("第二个键", 11.0));
		hitKeySecond.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		hitKeySecond.Width = 64.0;
		hitKeySecond.VerticalAlignment = VerticalAlignment.Center;
		stackPanel2.Children.Add(hitKeySecond);
		stackPanel.Children.Add(stackPanel2);
		hitKeyStatus.Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93));
		hitKeyStatus.MaxHeight = 34.0;
		hitKeyStatus.TextWrapping = TextWrapping.Wrap;
		hitKeyStatus.Margin = new Thickness(0.0, 2.0, 0.0, 8.0);
		stackPanel.Children.Add(hitKeyStatus);
		SyncHitKeyPanel();
		StackPanel stackPanel3 = new StackPanel();
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition
				{
					Width = new GridLength(1.0, GridUnitType.Star)
				}
			}
		};
		Grid earlyGrid = new Grid();
		earlyGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		earlyGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		TextBlock earlyLabel = Label("提前（毫秒）", 12.0);
		earlyLabel.VerticalAlignment = VerticalAlignment.Center;
		earlyLabel.Margin = new Thickness(0.0, 0.0, 12.0, 4.0);
		earlyGrid.Children.Add(earlyLabel);
		keysOnlyEarly.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyEarly.Margin = new Thickness(0.0, 0.0, 8.0, 4.0);
		keysOnlyEarly.Width = 72.0;
		keysOnlyEarly.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyEarly.HorizontalAlignment = HorizontalAlignment.Left;
		keysOnlyEarly.ToolTip = "最多允许提前多少毫秒；0 表示不提前。想让整体偏后就把它留 0，把延后调大。";
		AutomationProperties.SetName(keysOnlyEarly, "仅按键随机延迟提前上限（毫秒），0 表示不提前");
		Grid.SetColumn(keysOnlyEarly, 1);
		earlyGrid.Children.Add(keysOnlyEarly);
		keysOnlyEarlyError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyEarlyError.MaxHeight = 20.0;
		keysOnlyEarlyError.Margin = new Thickness(0.0);
		stackPanel3.Children.Add(earlyGrid);
		stackPanel3.Children.Add(keysOnlyEarlyError);
		editingControls.Add(keysOnlyEarly);
		keysOnlyEarly.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadKeysOnlyEarlyInput(out var earlyValue))
				{
					keysOnlyEarlyError.Text = "提前上限请填 0～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyEarlyError.Text = "";
					defaultKeysOnlyEarlyMs = earlyValue;
					validKeysOnlyEarlyMs = earlyValue;
					ApplyKeysOnlyEarly();
				}
			}
		};
		TextBlock textBlock = Label("延后（毫秒）", 12.0);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 0.0, 12.0, 4.0);
		grid.Children.Add(textBlock);
		keysOnlyDelay.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyDelay.Margin = new Thickness(0.0, 0.0, 8.0, 4.0);
		keysOnlyDelay.Width = 72.0;
		keysOnlyDelay.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyDelay.HorizontalAlignment = HorizontalAlignment.Left;
		keysOnlyDelay.ToolTip = "最多允许延后多少毫秒；0 表示不延后。想整体靠后就调大这个。";
		AutomationProperties.SetName(keysOnlyDelay, "仅按键随机延迟延后上限（毫秒）");
		Grid.SetColumn(keysOnlyDelay, 1);
		grid.Children.Add(keysOnlyDelay);
		keysOnlyDelayError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyDelayError.MaxHeight = 20.0;
		keysOnlyDelayError.Margin = new Thickness(0.0);
		stackPanel3.Children.Add(grid);
		stackPanel3.Children.Add(keysOnlyDelayError);
		editingControls.Add(keysOnlyDelay);
		StackPanel stackPanel4 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock textBlock2 = Label("方向", 12.0);
		textBlock2.VerticalAlignment = VerticalAlignment.Center;
		textBlock2.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel4.Children.Add(textBlock2);
		keysOnlyDirectionChoice.Items.Clear();
		keysOnlyDirectionChoice.Items.Add("延后（光标到位后再等）");
		keysOnlyDirectionChoice.Items.Add("提前（音符前 X ms 按下）");
		keysOnlyDirectionChoice.Items.Add("前后都有（每次随机）");
		keysOnlyDirectionChoice.SelectedIndex = (int)defaultKeysOnlyDirection;
		AutomationProperties.SetName(keysOnlyDirectionChoice, "仅按键随机延迟方向");
		keysOnlyDirectionChoice.SelectionChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				defaultKeysOnlyDirection = (KeysOnlyJitterDirection)Math.Max(0, keysOnlyDirectionChoice.SelectedIndex);
				ApplyKeysOnlyDirection();
			}
		};
		stackPanel4.Children.Add(keysOnlyDirectionChoice);
		stackPanel3.Children.Add(stackPanel4);
		StackPanel stackPanel5 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock textBlock3 = Label("随机方式", 12.0);
		textBlock3.VerticalAlignment = VerticalAlignment.Center;
		textBlock3.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel5.Children.Add(textBlock3);
		keysOnlyShapeChoice.Items.Clear();
		keysOnlyShapeChoice.Items.Add("均匀（每次等概率）");
		keysOnlyShapeChoice.Items.Add("三角（峰值可调，向两端递减）");
		keysOnlyShapeChoice.SelectedIndex = (int)defaultKeysOnlyShape;
		AutomationProperties.SetName(keysOnlyShapeChoice, "仅按键随机延迟分布");
		keysOnlyShapeChoice.SelectionChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				defaultKeysOnlyShape = (KeysOnlyJitterShape)Math.Max(0, keysOnlyShapeChoice.SelectedIndex);
				ApplyKeysOnlyShape();
			}
		};
		stackPanel5.Children.Add(keysOnlyShapeChoice);
		stackPanel3.Children.Add(stackPanel5);
		StackPanel stackPanel6 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock textBlock4 = Label("最常见（毫秒）", 12.0);
		textBlock4.VerticalAlignment = VerticalAlignment.Center;
		textBlock4.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel6.Children.Add(textBlock4);
		keysOnlyPeak.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyPeak.Width = 64.0;
		keysOnlyPeak.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyPeak.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		keysOnlyPeak.ToolTip = "随机数值最常落在哪里；正数偏晚、负数偏早、0 在音符上。";
		AutomationProperties.SetName(keysOnlyPeak, "仅按键随机延迟峰值（毫秒）");
		stackPanel6.Children.Add(keysOnlyPeak);
		stackPanel6.Children.Add(new TextBlock
		{
			Text = "  正数偏晚 / 负数偏早 / 0 在音符上",
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93))
		});
		stackPanel3.Children.Add(stackPanel6);
		keysOnlyPeakError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyPeakError.MaxHeight = 20.0;
		keysOnlyPeakError.Margin = new Thickness(0.0);
		stackPanel3.Children.Add(keysOnlyPeakError);
		editingControls.Add(keysOnlyPeak);
		keysOnlyPeak.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadKeysOnlyPeak(out var value6))
				{
					keysOnlyPeakError.Text = "峰值请填 -1000～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyPeakError.Text = "";
					defaultKeysOnlyPeakMs = value6;
					ApplyKeysOnlyShape();
				}
			}
		};
		StackPanel stackPanel7 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock textBlock5 = Label("尾部提前（毫秒）", 12.0);
		textBlock5.VerticalAlignment = VerticalAlignment.Center;
		textBlock5.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel7.Children.Add(textBlock5);
		keysOnlyTailLift.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyTailLift.Width = 72.0;
		keysOnlyTailLift.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyTailLift.ToolTip = "滑条尾最多提前多少毫秒松手；0 表示不提前。提前太多容易掉尾判。";
		AutomationProperties.SetName(keysOnlyTailLift, "仅按键滑条尾部提前（毫秒）");
		stackPanel7.Children.Add(keysOnlyTailLift);
		stackPanel7.Children.Add(new TextBlock
		{
			Text = "  只对滑条 · 0 为关闭 · 会降低准确度",
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93))
		});
		stackPanel3.Children.Add(stackPanel7);
		StackPanel tailLateRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock tailLateLabel = Label("尾部抬起（毫秒）", 12.0);
		tailLateLabel.VerticalAlignment = VerticalAlignment.Center;
		tailLateLabel.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		tailLateRow.Children.Add(tailLateLabel);
		keysOnlyTailLate.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyTailLate.Width = 72.0;
		keysOnlyTailLate.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyTailLate.ToolTip = "滑条尾多按住多少毫秒再松手；0 表示不加。不会越过下一个物件。";
		AutomationProperties.SetName(keysOnlyTailLate, "仅按键滑条尾部延迟抬起（毫秒）");
		tailLateRow.Children.Add(keysOnlyTailLate);
		tailLateRow.Children.Add(new TextBlock
		{
			Text = "  只对滑条 · 0 为关闭 · 不会吃下一颗",
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93))
		});
		stackPanel3.Children.Add(tailLateRow);
		keysOnlyTailLate.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadKeysOnlyTailLate(out var lateValue))
				{
					keysOnlyTailLateError.Text = "尾部抬起请填 0～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyTailLateError.Text = "";
					defaultKeysOnlyTailLateMs = lateValue;
					ApplyKeysOnlyTailLift();
				}
			}
		};
		keysOnlyTailLateError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyTailLateError.MaxHeight = 20.0;
		keysOnlyTailLateError.Margin = new Thickness(0.0);

		StackPanel fallbackRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock fallbackLabel = Label("最后按下（毫秒）", 12.0);
		fallbackLabel.VerticalAlignment = VerticalAlignment.Center;
		fallbackLabel.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		fallbackRow.Children.Add(fallbackLabel);
		keysOnlyFallback.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyFallback.Width = 72.0;
		keysOnlyFallback.Margin = new Thickness(0.0, 0.0, 0.0, 0.0);
		keysOnlyFallback.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyFallback.ToolTip = "最早什么时候补按；0 表示不管。太晚按仍然可能不算命中。";
		AutomationProperties.SetName(keysOnlyFallback, "仅按键最后按下时间（毫秒）");
		fallbackRow.Children.Add(keysOnlyFallback);
		fallbackRow.Children.Add(new TextBlock
		{
			Text = " ～ ",
			FontSize = 12.0,
			VerticalAlignment = VerticalAlignment.Center
		});
		keysOnlyFallbackMax.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyFallbackMax.Width = 72.0;
		keysOnlyFallbackMax.Margin = new Thickness(4.0, 0.0, 8.0, 0.0);
		keysOnlyFallbackMax.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyFallbackMax.ToolTip = "最晚什么时候补按。填得比左边小会自动抬到左边，也就是固定值。";
		AutomationProperties.SetName(keysOnlyFallbackMax, "仅按键最后按下时间上限（毫秒）");
		fallbackRow.Children.Add(keysOnlyFallbackMax);
		fallbackRow.Children.Add(new TextBlock
		{
			Text = "  左=最早，右=最晚；两边相同就是固定值，最右不会小于最左",
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93))
		});
		stackPanel3.Children.Add(fallbackRow);
		// 输入过程中只做校验，绝不改写文本框（否则会把 "3" 立刻补成 "30"，再把 "0" 接成 "030"）。
		keysOnlyFallback.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadMilliseconds(keysOnlyFallback, out var fallbackValue))
				{
					keysOnlyFallbackError.Text = "最后按下请填 0～1000 毫秒；当前值不能运行。";
				}
				else
				{
					defaultKeysOnlyFallbackMs = fallbackValue;
					keysOnlyFallbackError.Text = (defaultKeysOnlyFallbackMaxMs < fallbackValue) ? "右边不能小于左边，离开输入框时会自动对齐。" : "";
					ApplyKeysOnlyFallback();
				}
			}
		};
		keysOnlyFallbackMax.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadMilliseconds(keysOnlyFallbackMax, out var fallbackMaxValue))
				{
					keysOnlyFallbackError.Text = "右边请填 0～1000 毫秒；当前值不能运行。";
				}
				else
				{
					defaultKeysOnlyFallbackMaxMs = fallbackMaxValue;
					keysOnlyFallbackError.Text = (fallbackMaxValue < defaultKeysOnlyFallbackMs) ? "右边不能小于左边，离开输入框时会自动对齐。" : "";
					ApplyKeysOnlyFallback();
				}
			}
		};
		// 离开输入框或按回车时统一整理：取整、夹到 0~1000、右边不小于左边、去掉前导零。
		keysOnlyFallback.LostFocus += delegate { CommitFallbackRange(); };
		keysOnlyFallbackMax.LostFocus += delegate { CommitFallbackRange(); };
		keysOnlyFallback.PreviewKeyDown += delegate(object sender, KeyEventArgs args)
		{
			if (args.Key == Key.Enter)
			{
				CommitFallbackRange();
				args.Handled = true;
			}
		};
		keysOnlyFallbackMax.PreviewKeyDown += delegate(object sender, KeyEventArgs args)
		{
			if (args.Key == Key.Enter)
			{
				CommitFallbackRange();
				args.Handled = true;
			}
		};
		editingControls.Add(keysOnlyFallbackMax);
		keysOnlyFallbackError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyFallbackError.MaxHeight = 20.0;
		keysOnlyFallbackError.Margin = new Thickness(0.0);
		stackPanel3.Children.Add(keysOnlyFallbackError);
		editingControls.Add(keysOnlyFallback);
		stackPanel3.Children.Add(keysOnlyTailLateError);
		editingControls.Add(keysOnlyTailLate);
		keysOnlyTailLiftError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyTailLiftError.MaxHeight = 20.0;
		keysOnlyTailLiftError.Margin = new Thickness(0.0);
		stackPanel3.Children.Add(keysOnlyTailLiftError);
		editingControls.Add(keysOnlyTailLift);
		keysOnlyTailLift.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				if (!ReadKeysOnlyTailLift(out var value5))
				{
					keysOnlyTailLiftError.Text = "尾部提前请填 0～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyTailLiftError.Text = "";
					defaultKeysOnlyTailLiftMs = value5;
					ApplyKeysOnlyTailLift();
				}
			}
		};
		stackPanel.Children.Add(stackPanel3);
		StackPanel stackPanel8 = new StackPanel();
		StackPanel stackPanel9 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		TextBlock textBlock6 = Label("按住（毫秒）", 12.0);
		textBlock6.VerticalAlignment = VerticalAlignment.Center;
		textBlock6.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		stackPanel9.Children.Add(textBlock6);
		keysOnlyHold.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyHold.Width = 72.0;
		keysOnlyHold.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyHold.ToolTip = "圆圈按下后按住多少毫秒；填 20 等于关闭。只影响键的占用，不影响判定。";
		AutomationProperties.SetName(keysOnlyHold, "仅按键圆圈按住时长上限（毫秒）");
		stackPanel9.Children.Add(keysOnlyHold);
		TextBlock textBlock7 = Label("峰值", 12.0);
		textBlock7.VerticalAlignment = VerticalAlignment.Center;
		textBlock7.Margin = new Thickness(16.0, 0.0, 8.0, 0.0);
		stackPanel9.Children.Add(textBlock7);
		keysOnlyHoldPeak.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		keysOnlyHoldPeak.Width = 64.0;
		keysOnlyHoldPeak.VerticalAlignment = VerticalAlignment.Center;
		keysOnlyHoldPeak.ToolTip = "按住时长最常落在哪；默认 20，也就是最常按最短时间。";
		AutomationProperties.SetName(keysOnlyHoldPeak, "仅按键按住时长峰值（毫秒）");
		stackPanel9.Children.Add(keysOnlyHoldPeak);
		stackPanel9.Children.Add(new TextBlock
		{
			Text = "  三角分布 · 只对圆圈 · 两键互不影响",
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93))
		});
		stackPanel8.Children.Add(stackPanel9);
		keysOnlyHoldError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		keysOnlyHoldError.MaxHeight = 20.0;
		keysOnlyHoldError.Margin = new Thickness(0.0);
		stackPanel8.Children.Add(keysOnlyHoldError);
		editingControls.Add(keysOnlyHold);
		AutomationProperties.SetName(keysOnlyManualSpinner, "仅按键转盘由玩家手动按住");
		keysOnlyManualSpinner.Checked += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				ApplyManualSpinner(value: true);
			}
		};
		keysOnlyManualSpinner.Unchecked += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				ApplyManualSpinner(value: false);
			}
		};
		stackPanel8.Children.Add(keysOnlyManualSpinner);
		editingControls.Add(keysOnlyManualSpinner);
		stackPanel.Children.Add(stackPanel8);
		// 版面重组：击打键 / 延迟 / 进阶。控件本身与事件绑定完全不变，只换归属面板。
		// 必须先摘掉旧父级，否则 WPF 会拒绝把同一控件挂到第二个面板上。
		UIElement[] shared = stackPanel3.Children.Cast<UIElement>().ToArray();
		stackPanel3.Children.Clear();
		stackPanel.Children.Clear();
		// 延迟页只留日常要动的三项：提前、延后、方向。其余调参项归到「进阶」。
		StackPanel delayPanel = new StackPanel();
		delayPanel.Children.Add(shared[0]);
		delayPanel.Children.Add(shared[1]);
		delayPanel.Children.Add(shared[2]);
		delayPanel.Children.Add(shared[3]);
		delayPanel.Children.Add(shared[4]);
		StackPanel advancedPanel = new StackPanel();
		advancedPanel.Children.Add(shared[5]);
		advancedPanel.Children.Add(shared[6]);
		advancedPanel.Children.Add(shared[7]);
		advancedPanel.Children.Add(stackPanel8);
		advancedPanel.Children.Add(shared[8]);
		advancedPanel.Children.Add(shared[13]);
		advancedPanel.Children.Add(shared[9]);
		advancedPanel.Children.Add(shared[12]);
		advancedPanel.Children.Add(shared[10]);
		advancedPanel.Children.Add(shared[11]);
		StackPanel keysPanel = new StackPanel();
		keysPanel.Children.Add(wrapPanel);
		keysPanel.Children.Add(stackPanel2);
		keysPanel.Children.Add(hitKeyStatus);
		TabControl sections = new TabControl
		{
			FontSize = 11.0,
			Padding = new Thickness(0.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
		sections.Items.Add(new TabItem
		{
			Header = "击打键",
			Content = keysPanel
		});
		sections.Items.Add(new TabItem
		{
			Header = "提前 / 延后",
			Content = delayPanel
		});
		sections.Items.Add(new TabItem
		{
			Header = "进阶",
			Content = advancedPanel
		});
		sections.SelectedIndex = 1;
		AnimateTabs(sections);
		return sections;
		keysOnlyHold.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				double value4;
				if (!ReadKeysOnlyHold(out var value3))
				{
					keysOnlyHoldError.Text = "按住时长请填 20～1000 毫秒；当前值不能运行。";
				}
				else if (!ReadKeysOnlyHoldPeak(out value4))
				{
					keysOnlyHoldError.Text = "按住峰值请填 -1000～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyHoldError.Text = "";
					defaultKeysOnlyHoldMs = value3;
					defaultKeysOnlyHoldPeakMs = value4;
					ApplyKeysOnlyHold();
				}
			}
		};
		keysOnlyHoldPeak.TextChanged += delegate
		{
			if (!syncingPanel && !restoringWorkspace && execution == null)
			{
				double value2;
				if (!ReadKeysOnlyHold(out var value))
				{
					keysOnlyHoldError.Text = "按住时长请填 20～1000 毫秒；当前值不能运行。";
				}
				else if (!ReadKeysOnlyHoldPeak(out value2))
				{
					keysOnlyHoldError.Text = "按住峰值请填 -1000～1000 毫秒；当前值不能运行。";
				}
				else
				{
					keysOnlyHoldError.Text = "";
					defaultKeysOnlyHoldMs = value;
					defaultKeysOnlyHoldPeakMs = value2;
					ApplyKeysOnlyHold();
				}
			}
		};
		stackPanel3.Children.Add(new TextBlock
		{
			Text = "每次按下独立抽取 · 严格等待 · 0 为关闭",
			FontSize = 11.0,
			TextWrapping = TextWrapping.Wrap,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93)),
			Margin = new Thickness(0.0, 3.0, 0.0, 4.0)
		});
		stackPanel3.Children.Add(new TextBlock
		{
			Text = "仅按键有效；松键与紧急停止不延迟。可能降低判定。",
			FontSize = 11.0,
			TextWrapping = TextWrapping.Wrap,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93)),
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		keysOnlyDelay.TextChanged += delegate
		{
			if (syncingPanel || restoringWorkspace || execution != null)
			{
				return;
			}
			try
			{
				ReadKeysOnlyDelay();
				keysOnlyDelayError.Text = "";
				foreach (QueueItem item in queue)
				{
					item.KeysOnlyDelayMsReal = validKeysOnlyDelayMs;
			item.KeysOnlyEarlyMsReal = validKeysOnlyEarlyMs;
			item.KeysOnlyFallbackMsReal = defaultKeysOnlyFallbackMs;
					if (item.Control == ControlMode.KeysOnly)
					{
						item.Completed = false;
						item.Outcome = "等待";
						item.RunTarget = null;
						item.Limits = "";
					}
				}
				queueGrid.Items.Refresh();
				if (!rendering)
				{
					SaveWorkspace();
				}
			}
			catch (ArgumentException)
			{
				keysOnlyDelayError.Text = "请输入 0～1000 毫秒；当前值不能运行。";
			}
		};
	}

	/// <summary>
	/// 把「最后按下」两个框整理成规范文本：取整、夹到 0~1000、右边不小于左边、去掉前导零
	/// （"030" → "30"）。只在离开输入框或按回车时调用，避免打断正常输入。
	/// </summary>
	private void CommitFallbackRange()
	{
		if (syncingPanel || restoringWorkspace || execution != null)
		{
			return;
		}
		// 宽松解析：超范围的值也要能夹取，所以不在这里用带范围校验的 ReadMilliseconds。
		if (!double.TryParse(keysOnlyFallback.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double lowerValue)
			|| !double.IsFinite(lowerValue)
			|| !double.TryParse(keysOnlyFallbackMax.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double upperValue)
			|| !double.IsFinite(upperValue))
		{
			keysOnlyFallbackError.Text = "最后按下请填 0～1000 毫秒；当前值不能运行。";
			return;
		}
		lowerValue = Math.Clamp(Math.Round(lowerValue), 0.0, 1000.0);
		upperValue = Math.Clamp(Math.Round(upperValue), 0.0, 1000.0);
		if (upperValue < lowerValue)
		{
			upperValue = lowerValue;
		}
		string lowerText = lowerValue.ToString("0", CultureInfo.InvariantCulture);
		string upperText = upperValue.ToString("0", CultureInfo.InvariantCulture);
		if (keysOnlyFallback.Text != lowerText || keysOnlyFallbackMax.Text != upperText)
		{
			syncingPanel = true;
			try
			{
				keysOnlyFallback.Text = lowerText;
				keysOnlyFallbackMax.Text = upperText;
			}
			finally
			{
				syncingPanel = false;
			}
		}
		defaultKeysOnlyFallbackMs = lowerValue;
		defaultKeysOnlyFallbackMaxMs = upperValue;
		keysOnlyFallbackError.Text = "";
		ApplyKeysOnlyFallback();
	}

	private void ApplyKeysOnlyDirection()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyJitterDirection = defaultKeysOnlyDirection;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private void ApplyKeysOnlyShape()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyJitterShape = defaultKeysOnlyShape;
			item.KeysOnlyJitterPeakMsReal = defaultKeysOnlyPeakMs;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private bool ReadKeysOnlyPeak(out double value)
	{
		value = 0.0;
		if (!double.TryParse(keysOnlyPeak.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
		{
			return false;
		}
		if (double.IsFinite(value))
		{
			double num = value;
			if (num >= -1000.0)
			{
				return num <= 1000.0;
			}
			return false;
		}
		return false;
	}

	private void ApplyKeysOnlyEarly()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyEarlyMsReal = defaultKeysOnlyEarlyMs;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private void ApplyKeysOnlyFallback()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyFallbackMsReal = defaultKeysOnlyFallbackMs;
			item.KeysOnlyFallbackMaxMsReal = defaultKeysOnlyFallbackMaxMs;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private void ApplyKeysOnlyTailLift()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyTailLiftMsReal = defaultKeysOnlyTailLiftMs;
			item.KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs;
			item.KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private bool ReadKeysOnlyTailLift(out double value)
	{
		value = 0.0;
		if (!double.TryParse(keysOnlyTailLift.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
		{
			return false;
		}
		if (double.IsFinite(value))
		{
			double num = value;
			if (num >= 0.0)
			{
				return num <= 1000.0;
			}
			return false;
		}
		return false;
	}

	private void ApplyManualSpinner(bool value)
	{
		defaultKeysOnlyManualSpinner = value;
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyManualSpinner = value;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private void ApplyKeysOnlyHold()
	{
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyHoldMsReal = defaultKeysOnlyHoldMs;
			item.KeysOnlyHoldPeakMsReal = defaultKeysOnlyHoldPeakMs;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private bool ReadKeysOnlyHold(out double value)
	{
		value = 0.0;
		if (!double.TryParse(keysOnlyHold.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
		{
			return false;
		}
		if (double.IsFinite(value))
		{
			double num = value;
			if (num >= 20.0)
			{
				return num <= 1000.0;
			}
			return false;
		}
		return false;
	}

	private bool ReadKeysOnlyHoldPeak(out double value)
	{
		value = 0.0;
		if (!double.TryParse(keysOnlyHoldPeak.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
		{
			return false;
		}
		if (double.IsFinite(value))
		{
			double num = value;
			if (num >= -1000.0)
			{
				return num <= 1000.0;
			}
			return false;
		}
		return false;
	}

	private static Style MapTitleStyle(string property)
	{
		return new Style(typeof(TextBlock))
		{
			Setters = 
			{
				(SetterBase)new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis),
				(SetterBase)new Setter(FrameworkElement.MarginProperty, new Thickness(6.0, 0.0, 8.0, 0.0)),
				(SetterBase)new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center),
				(SetterBase)new Setter(FrameworkElement.ToolTipProperty, new Binding(property))
			}
		};
	}

	private UIElement CompatibilityLayout()
	{
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(16.0, 12.0, 16.0, 12.0)
		};
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 13.0),
			Background = Brushes.Transparent
		};
		UIElement element = WindowDots();
		DockPanel.SetDock(element, Dock.Right);
		dockPanel2.Children.Add(element);
		Button button = Button("停止 · F12", delegate
		{
			Stop();
			Notify("已停止输入", "软件输入已停止。返回选歌后可重新运行未完成项。");
			return Task.CompletedTask;
		});
		button.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		button.Background = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 240, 233));
		WindowChrome.SetIsHitTestVisibleInChrome(button, hitTestVisible: true);
		DockPanel.SetDock(button, Dock.Right);
		dockPanel2.Children.Add(button);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(2.0, 0.0, 16.0, 0.0),
			MinWidth = 100.0
		};
		stackPanel.Children.Add(greeting);
		stackPanel.Children.Add(welcomeLine);
		dockPanel2.Children.Add(stackPanel);
		dockPanel.Children.Add(Top(dockPanel2));
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 5.0, 0.0, 0.0)
		};
		TextBlock textBlock = Label(AppVersion.Display, 11.0);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
		stackPanel2.Children.Add(textBlock);
		TextBlock textBlock2 = headerMark;
		textBlock2.Cursor = Cursors.Hand;
		textBlock2.MouseLeftButtonUp += delegate
		{
			OpenAuthorPage();
		};
		WindowChrome.SetIsHitTestVisibleInChrome(textBlock2, hitTestVisible: true);
		stackPanel2.Children.Add(textBlock2);
		DockPanel.SetDock(stackPanel2, Dock.Bottom);
		dockPanel.Children.Add(stackPanel2);
		TabControl tabControl = new TabControl
		{
			SelectedIndex = 0
		};
		tabControl.Items.Add(new TabItem
		{
			Header = "\ud83c\udfb5 谱面与队列",
			Content = QueueWorkspace()
		});
		tabControl.Items.Add(new TabItem
		{
			Header = "游戏连接",
			Content = EnvironmentView()
		});
		AnimateTabs(tabControl);
		dockPanel.Children.Add(tabControl);
		Grid grid = new Grid();
		workspaceSurface = new Border
		{
			CornerRadius = new CornerRadius(0.0),
			Background = new SolidColorBrush(Color.FromRgb(214, 239, 226)),
			Child = dockPanel
		};
		grid.Children.Add(workspaceSurface);
		Panel.SetZIndex(noticeHost, 100);
		grid.Children.Add(noticeHost);
		RefreshWelcome();
		InitializeNotices();
		return grid;
	}

	private UIElement QueueWorkspace()
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star),
			MinWidth = 220.0
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.15, GridUnitType.Star),
			MinWidth = 320.0
		});
		DockPanel obj = new DockPanel
		{
			Children = { Top(Label("\ud83c\udfb5 谱面库", 17.0)) }
		};
		search.ToolTip = "搜索歌曲、作者或难度";
		search.TextChanged += delegate
		{
			ApplyFilter();
		};
		obj.Children.Add(Top(search));
		Expander element = new Expander
		{
			Header = "筛选与排序",
			Content = LibraryControls(),
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		obj.Children.Add(Top(element));
		WrapPanel element2 = new WrapPanel
		{
			Children = 
			{
				(UIElement)Button("添加所选到队列 →", delegate
				{
					AddSelection();
					return Task.CompletedTask;
				}, primary: true, locks: true),
				(UIElement)Button("刷新谱面库", Scan, primary: false, locks: true),
				(UIElement)Button("取消扫描", delegate
				{
					scanCancellation?.Cancel();
					return Task.CompletedTask;
				})
			}
		};
		obj.Children.Add(Top(element2));
		libraryGrid.IsReadOnly = true;
		libraryGrid.ItemsSource = library;
		libraryGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "歌曲 / 难度",
			Binding = new Binding("Display"),
			ElementStyle = MapTitleStyle("Display"),
			Width = new DataGridLength(1.0, DataGridLengthUnitType.Star)
		});
		libraryGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "原始★",
			Binding = new Binding("StarDisplay"),
			Width = 58.0
		});
		libraryGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "时长",
			Binding = new Binding("LengthDisplay"),
			Width = 55.0
		});
		CollectionViewSource.GetDefaultView(library).Filter = (object o) => o is LibraryEntry entry && filter.Matches(entry);
		obj.Children.Add(libraryGrid);
		editingControls.Add(libraryGrid);
		Border border = Card(obj);
		border.Background = new SolidColorBrush(Color.FromArgb(218, 221, 244, 232));
		grid.Children.Add(border);
		Grid grid2 = new Grid();
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(0.62, GridUnitType.Star),
			MinHeight = 250.0
		});
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(0.38, GridUnitType.Star),
			MinHeight = 120.0
		});
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel();
		StackPanel settingsHeader = stackPanel;
		settingsHeader.Children.Add(playbackHeading);
		settingsHeader.Children.Add(ModeControls());
		StackPanel stackPanel2 = new StackPanel();
		keysOnlyTarget.Checked += delegate
		{
			ChangeKeysOnlyTarget();
		};
		keysOnlyTarget.Unchecked += delegate
		{
			ChangeKeysOnlyTarget();
		};
		editingControls.Add(keysOnlyTarget);
		AutomationProperties.SetName(keysOnlyTarget, "仅按键目标准确度");
		Grid grid3 = new Grid();
		grid3.ColumnDefinitions.Add(fixedAccuracyColumn);
		grid3.ColumnDefinitions.Add(new ColumnDefinition());
		fixedAccuracyLabel.VerticalAlignment = VerticalAlignment.Center;
		fixedAccuracyLabel.Margin = new Thickness(0.0);
		grid3.Children.Add(fixedAccuracyLabel);
		grid3.Children.Add(keysOnlyTarget);
		target.Padding = new Thickness(8.0, 4.0, 8.0, 4.0);
		target.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		Grid.SetColumn(target, 1);
		grid3.Children.Add(target);
		stackPanel2.Children.Add(grid3);
		randomAccuracy.Content = "每首随机准确度";
		randomAccuracy.Margin = new Thickness(0.0, 0.0, 0.0, 5.0);
		stackPanel2.Children.Add(randomAccuracy);
		Grid grid4 = new Grid();
		grid4.ColumnDefinitions.Add(new ColumnDefinition());
		grid4.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(22.0)
		});
		grid4.ColumnDefinitions.Add(new ColumnDefinition());
		TextBox textBox = accuracyMin;
		Thickness padding = (accuracyMax.Padding = new Thickness(8.0, 4.0, 8.0, 4.0));
		textBox.Padding = padding;
		TextBox textBox2 = accuracyMin;
		padding = (accuracyMax.Margin = new Thickness(0.0, 0.0, 0.0, 4.0));
		textBox2.Margin = padding;
		accuracyMin.ToolTip = "随机下限 %，0–100";
		accuracyMax.ToolTip = "随机上限 %，0–100";
		grid4.Children.Add(accuracyMin);
		TextBlock textBlock = Label("—", 12.0);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(textBlock, 1);
		grid4.Children.Add(textBlock);
		Grid.SetColumn(accuracyMax, 2);
		grid4.Children.Add(accuracyMax);
		stackPanel2.Children.Add(grid4);
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "下限 % — 上限 % · 每首规划前抽取一次",
			FontSize = 11.0,
			Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93)),
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		rangeError.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text")
		{
			Source = rangeError
		});
		rangeError.Foreground = new SolidColorBrush(Color.FromRgb(163, 61, 54));
		rangeError.Margin = new Thickness(0.0);
		rangeError.MaxHeight = 28.0;
		stackPanel2.Children.Add(rangeError);
		StackPanel stackPanel3 = new StackPanel();
		editScope.Margin = new Thickness(0.0, 0.0, 0.0, 4.0);
		editScope.FontSize = 11.0;
		editScope.MaxHeight = 17.0;
		editScope.TextWrapping = TextWrapping.NoWrap;
		editScope.TextTrimming = TextTrimming.CharacterEllipsis;
		stackPanel3.Children.Add(editScope);
		stackPanel3.Children.Add(modSelector);
		modSelector.Patch += PatchSelectedMods;
		modSelector.Rejected += delegate(string message)
		{
			ReportFault(new ArgumentException(message));
		};
		settingsTabs.Items.Add(new TabItem
		{
			Header = "准确度",
			Content = stackPanel2
		});
		settingsTabs.Items.Add(new TabItem
		{
			Header = "Mods",
			Content = stackPanel3
		});
		settingsTabs.Items.Add(new TabItem
		{
			Header = "开局",
			Content = OpeningControls()
		});
		keysOnlyDelayTab.Content = KeysOnlyDelayControls();
		settingsTabs.Items.Add(keysOnlyDelayTab);
		AnimateTabs(settingsTabs);
		ScrollViewer settingsScroll = new ScrollViewer
		{
			Content = settingsTabs,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Padding = new Thickness(0.0, 0.0, 4.0, 0.0)
		};
		randomAccuracy.Checked += delegate
		{
			AccuracyChanged();
		};
		randomAccuracy.Unchecked += delegate
		{
			AccuracyChanged();
		};
		accuracyMin.TextChanged += delegate
		{
			AccuracyChanged();
		};
		accuracyMax.TextChanged += delegate
		{
			AccuracyChanged();
		};
		target.TextChanged += delegate
		{
			UpdateTarget();
		};
		Control[] array = new Control[5] { target, randomAccuracy, accuracyMin, accuracyMax, offlineOnly };
		foreach (Control item in array)
		{
			editingControls.Add(item);
		}
		estimate.FontSize = 11.0;
		estimate.Margin = new Thickness(0.0, 5.0, 0.0, 6.0);
		estimate.MaxHeight = 29.0;
		Grid settingsHost = new Grid();
		settingsHost.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		settingsHost.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		settingsHost.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		settingsHost.Children.Add(settingsHeader);
		Grid.SetRow(settingsScroll, 1);
		settingsHost.Children.Add(settingsScroll);
		Grid.SetRow(estimate, 2);
		settingsHost.Children.Add(estimate);
		grid2.Children.Add(settingsHost);
		queueGrid.ItemsSource = queue;
		queueGrid.SelectionChanged += delegate
		{
			SyncQueuePanel();
		};
		queueGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "模式",
			Binding = new Binding("ModeText"),
			IsReadOnly = true,
			Width = 52.0
		});
		queueGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "谱面",
			Binding = new Binding("Title"),
			ElementStyle = MapTitleStyle("Title"),
			IsReadOnly = true,
			Width = new DataGridLength(1.0, DataGridLengthUnitType.Star)
		});
		queueGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "目标%",
			Binding = new Binding("TargetDisplay"),
			IsReadOnly = true,
			Width = 56.0
		});
		queueGrid.Columns.Add(ModsColumn());
		queueGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "状态",
			Binding = new Binding("Outcome"),
			IsReadOnly = true,
			Width = 54.0
		});
		queueGrid.Columns.Add(new DataGridTextColumn
		{
			Header = "估计",
			Binding = new Binding("Estimate"),
			IsReadOnly = true,
			Width = 54.0
		});
		Grid.SetRow(queueGrid, 1);
		grid2.Children.Add(queueGrid);
		editingControls.Add(queueGrid);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0)
		};
		runButton = Button("▶ 运行队列", RunQueue, primary: true, locks: true);
		wrapPanel.Children.Add(runButton);
		pause.Content = "曲间暂停";
		pause.ToolTip = "本张结束后暂停队列 · F9";
		pause.Margin = new Thickness(6.0, 0.0, 0.0, 8.0);
		pause.FontSize = 11.0;
		ContextMenu menu = new ContextMenu();
		Item("重新运行全部", async delegate
		{
			foreach (QueueItem item3 in queue)
			{
				item3.Completed = false;
				item3.Outcome = "等待";
			}
			SaveWorkspace();
			await RunQueue();
		});
		Item("重新规划所选", ReplanSelected);
		Item("上移所选", delegate
		{
			Move(-1);
			SaveWorkspace();
			return Task.CompletedTask;
		});
		Item("下移所选", delegate
		{
			Move(1);
			SaveWorkspace();
			return Task.CompletedTask;
		});
		Item("移除所选", delegate
		{
			QueueItem[] array2 = SelectedRows();
			foreach (QueueItem item2 in array2)
			{
				queue.Remove(item2);
			}
			SaveWorkspace();
			return Task.CompletedTask;
		});
		Button button = Button("•••", delegate
		{
			menu.IsOpen = true;
			return Task.CompletedTask;
		}, primary: false, locks: true);
		menu.PlacementTarget = button;
		button.ToolTip = "更多操作：重新规划、排序、移除、重新运行全部";
		wrapPanel.Children.Add(button);
		wrapPanel.Children.Add(pause);
		queueGrid.Columns[1].MinWidth = 100.0;
		queueGrid.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
		Grid.SetRow(wrapPanel, 2);
		grid2.Children.Add(wrapPanel);
		Border border2 = Card(grid2);
		border2.Background = new SolidColorBrush(Color.FromArgb(230, byte.MaxValue, 246, 222));
		border2.Margin = new Thickness(0.0);
		Grid.SetColumn(border2, 1);
		grid.Children.Add(border2);
		return grid;
		void Item(string text, Func<Task> action)
		{
			Func<Task> action2 = action;
			MenuItem menuItem = new MenuItem
			{
				Header = text
			};
			menuItem.Click += async delegate
			{
				await Guard(action2);
			};
			menu.Items.Add(menuItem);
			editingControls.Add(menuItem);
		}
	}

	private UIElement EnvironmentView()
	{
		StackPanel stackPanel = new StackPanel
		{
			MaxWidth = 900.0
		};
		stackPanel.Children.Add(Label("游戏连接", 20.0));
		stackPanel.Children.Add(offlineOnly);
		stackPanel.Children.Add(checks);
		stackPanel.Children.Add(preparationSummary);
		stackPanel.Children.Add(Button("检查连接", InspectEnvironment));
		stackPanel.Children.Add(Label("先打开 osu! 并进入单人选歌，再点上面的按钮。"));
		stackPanel.Children.Add(gameInstances);
		editingControls.Add(gameInstances);
		stackPanel.Children.Add(Button("刷新游戏实例", delegate
		{
			RefreshGameInstances();
			return Task.CompletedTask;
		}, primary: false, locks: true));
		osuPath.IsReadOnly = true;
		AddField(stackPanel, "已连接游戏", osuPath);
		AddField(stackPanel, "谱面目录", songsPath);
		stackPanel.Children.Add(Button("选择谱面目录", delegate
		{
			OpenFolderDialog openFolderDialog = new OpenFolderDialog();
			if (openFolderDialog.ShowDialog(this).GetValueOrDefault())
			{
				songsPath.Text = openFolderDialog.FolderName;
			}
			return Task.CompletedTask;
		}, primary: false, locks: true));
		AddField(stackPanel, "状态服务端口", port);
		AddField(stackPanel, "数据刷新间隔（毫秒，2~50）", precisePoll);
		editingControls.Add(precisePoll);
		stackPanel.Children.Add(Label("数字越小越灵敏，默认 4；改完要重启。", 11.0));
		AddField(stackPanel, "程序目录", new TextBox
		{
			Text = AppContext.BaseDirectory.TrimEnd(System.IO.Path.DirectorySeparatorChar),
			IsReadOnly = true
		});
		stackPanel.Children.Add(Button("打开程序目录", delegate
		{
			Process.Start(new ProcessStartInfo(AppContext.BaseDirectory)
			{
				UseShellExecute = true
			});
			return Task.CompletedTask;
		}));
		WrapPanel wrapPanel = new WrapPanel();
		wrapPanel.Children.Add(Button("保存并扫描", async delegate
		{
			SaveSettings();
			await Scan();
		}, primary: true, locks: true));
		wrapPanel.Children.Add(Button("连接状态服务", StartService));
		wrapPanel.Children.Add(Button("取消扫描", delegate
		{
			scanCancellation?.Cancel();
			return Task.CompletedTask;
		}));
		stackPanel.Children.Add(wrapPanel);
		stackPanel.Children.Add(Label("游戏画面需为 16:9，最高 4K；其他比例会被拦下。"));
		stackPanel.Children.Add(ViewportEditor());
		stackPanel.Children.Add(OverlaySettings());
		uiAnimations.IsChecked = settings.UiAnimations;
		stackPanel.Children.Add(uiAnimations);
		uiAnimations.Checked += delegate
		{
			SetAnimations(enabled: true);
		};
		uiAnimations.Unchecked += delegate
		{
			SetAnimations(enabled: false);
		};
		editingControls.Add(uiAnimations);
		diagnosticToggle.IsChecked = settings.DetailedDiagnostics;
		stackPanel.Children.Add(diagnosticToggle);
		editingControls.Add(diagnosticToggle);
		stackPanel.Children.Add(Label("三种操作方式都建议：关掉 Raw Input、灵敏度设为 1；lazer 接了数位板要关掉它的输入。F12 停止，F9 曲间暂停。"));
		stackPanel.Children.Add(logLocation);
		stackPanel.Children.Add(Button("打开日志文件夹", OpenLogs));
		stackPanel.Children.Add(Button("导出脱敏诊断包", ExportDiagnostics));
		stackPanel.Children.Add(Button("重试保存未落盘成绩", async delegate
		{
			await ResultStore.RetryPending();
			SaveWorkspace();
			Write("未落盘成绩已重新保存。");
		}));
		stackPanel.Children.Add(state);
		stackPanel.Children.Add(new Border
		{
			BorderBrush = Brushes.LightGray,
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(8.0),
			Child = new ScrollViewer
			{
				Content = log,
				Height = 200.0
			}
		});
		UIElement[] items = stackPanel.Children.Cast<UIElement>().ToArray();
		stackPanel.Children.Clear();
		// 以「选择谱面目录」按钮为界：它之前是日常连接操作，之后全归进阶。
		// （AddField 会加「标签 + 输入框」两个子元素，按固定条数切会把它劈开。）
		int boundary = Array.FindIndex(items, x => x is Button b && (b.Content as string) == "选择谱面目录");
		if (boundary < 0)
		{
			boundary = items.Length - 3;
		}
		int visibleCount = Math.Min(boundary + 1, items.Length - 2);
		for (int i = 0; i < visibleCount; i++)
		{
			stackPanel.Children.Add(items[i]);
			if (items[i] is Button button)
			{
				button.HorizontalAlignment = HorizontalAlignment.Left;
				button.Margin = new Thickness(0.0, 2.0, 8.0, 6.0);
				button.MinWidth = 120.0;
			}
		}
		StackPanel advancedStack = new StackPanel();
		for (int j = visibleCount; j < items.Length - 2; j++)
		{
			advancedStack.Children.Add(items[j]);
		}
		advancedStack.Children.Add(items[items.Length - 1]);
		stackPanel.Children.Add(new Expander
		{
			Header = "进阶设置",
			IsExpanded = false,
			Margin = new Thickness(0.0, 10.0, 0.0, 4.0),
			ToolTip = "端口、刷新间隔、程序目录、悬浮层、视口校准、日志与诊断。平时不用动。",
			Content = advancedStack
		});
		stackPanel.Children.Add(items[items.Length - 2]);
		return Card(new ScrollViewer
		{
			Content = stackPanel,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
	}

	private UIElement ViewportEditor()
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(Label("默认自动识别实际客户区、全屏输出及黑边。高级覆盖仅在明确需要时启用；布局变化会自动停用覆盖。数值均为物理像素。"));
		string[] array = new string[6] { "左偏移", "上偏移", "视口宽", "视口高", "渲染宽", "渲染高" };
		TextBox[] boxes = array.Select((string _) => Entry("")).ToArray();
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3
		};
		for (int i = 0; i < 6; i++)
		{
			StackPanel stackPanel2 = new StackPanel
			{
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			stackPanel2.Children.Add(Label(array[i]));
			stackPanel2.Children.Add(boxes[i]);
			uniformGrid.Children.Add(stackPanel2);
			editingControls.Add(boxes[i]);
		}
		stackPanel.Children.Add(uniformGrid);
		stackPanel.Children.Add(Button("读取当前客户区", delegate
		{
			using Process process2 = GameConnection.Require(runner.GameProcessId, osuPath.Text);
			ViewportGeometry geometry = Playfield.Read(process2.MainWindowHandle).Geometry;
			double[] array3 = new double[6] { 0.0, 0.0, geometry.Width, geometry.Height, geometry.Width, geometry.Height };
			for (int j = 0; j < 6; j++)
			{
				boxes[j].Text = array3[j].ToString(CultureInfo.InvariantCulture);
			}
			return Task.CompletedTask;
		}, primary: false, locks: true));
		stackPanel.Children.Add(Button("保存视口校准", delegate
		{
			using Process process = GameConnection.Require(runner.GameProcessId, osuPath.Text);
			Playfield playfield = Playfield.Read(process.MainWindowHandle);
			double[] array2 = boxes.Select((TextBox b) => Number(b, 0.0, 100000.0)).ToArray();
			ViewportCalibration viewportCalibration = new ViewportCalibration(playfield.Geometry.Width, playfield.Geometry.Height, array2[0], array2[1], array2[2], array2[3], array2[4], array2[5])
			{
				Dpi = playfield.Dpi,
				Display = client.Snapshot.Display
			};
			viewportCalibration.Apply(0.0, 0.0, playfield.Geometry.Width, playfield.Geometry.Height);
			settings = settings with
			{
				Calibration = viewportCalibration,
				CalibrationEnabled = true
			};
			runner.Calibration = viewportCalibration;
			SaveSettings();
			Write("高级视口覆盖已明确启用；布局变化后自动停用。");
			return Task.CompletedTask;
		}, primary: false, locks: true));
		stackPanel.Children.Add(Button("恢复自动视口", delegate
		{
			settings = settings with
			{
				CalibrationEnabled = false
			};
			runner.Calibration = null;
			SaveSettings();
			return Task.CompletedTask;
		}, primary: false, locks: true));
		return new Expander
		{
			Header = "高级 · 手动视口覆盖（默认关闭）",
			Content = stackPanel
		};
	}

	private void SetAnimations(bool enabled)
	{
		if (execution == null)
		{
			settings = settings with
			{
				UiAnimations = enabled
			};
			if (!rendering)
			{
				SaveSettings();
			}
			RefreshVisualPreferences();
			Notify(enabled ? "界面动效已开启" : "界面动效已关闭", enabled ? "软件独立控制，不修改 Windows 设置。" : "开关和提示仍可正常使用。");
		}
	}

	private Task InspectEnvironment()
	{
		List<string> list = new List<string>();
		LayoutDiagnostic layoutDiagnostic = null;
		try
		{
			using Process process = GameConnection.Require(runner.GameProcessId, osuPath.Text);
			GameConnection.RequirePermission(process);
			nint window = GameConnection.Window(process, allowPending: true);
			WindowDisplayObservation windowDisplayObservation = WindowsDisplay.Observe(window);
			GameSnapshot snapshot = client.Snapshot;
			layoutDiagnostic = LayoutDiagnostic.Capture(client, windowDisplayObservation, "environment-check");
			list.Add($"游戏：已连接 · 窗口可见 {windowDisplayObservation.Visible} · 最小化 {windowDisplayObservation.Minimized} · 前台 {windowDisplayObservation.Foreground}");
			ClientArea clientArea = windowDisplayObservation.Client;
			if ((object)clientArea != null)
			{
				list.Add($"实际客户区：{clientArea.Width:0}×{clientArea.Height:0} @ ({clientArea.X:0},{clientArea.Y:0}) · DPI {clientArea.Dpi}");
			}
			DisplayOutput output = windowDisplayObservation.Output;
			if ((object)output != null)
			{
				list.Add($"Windows 当前输入模式：{output.Width:0}×{output.Height:0} @ ({output.X:0},{output.Y:0}) · 面板信号 {output.PanelWidth:0}×{output.PanelHeight:0} · 缩放 {output.Scaling}");
			}
			else
			{
				list.Add("Windows 当前显示模式：" + (windowDisplayObservation.OutputIssue ?? "等待读取"));
			}
			DisplaySettings display = snapshot.Display;
			if ((object)display != null)
			{
				list.Add($"游戏配置：窗口 {display.WindowWidth:0}×{display.WindowHeight:0} · 全屏 {display.FullscreenWidth:0}×{display.FullscreenHeight:0} · 全屏 {display.Fullscreen} · 黑边 {display.Letterboxing?.ToString() ?? "未知"} · 偏移 {display.LetterboxPositionX}/{display.LetterboxPositionY}");
			}
			if (!windowDisplayObservation.Exists || windowDisplayObservation.WaitingForForeground(snapshot.Display))
			{
				list.Add("视口：已连接，等待返回游戏完成检查；运行队列时会先激活游戏并等待新布局。");
				AppLog.Info("environment-check", "Connected; fullscreen/background viewport check deferred", layoutDiagnostic);
				Notify("游戏已连接", "等待返回游戏完成视口检查；运行队列时会自动等待新布局。");
			}
			else
			{
				if (!client.Connected)
				{
					throw new IOException("状态服务未连接，暂不能确认视口。");
				}
				if (snapshot.Client == GameClientKind.Lazer && snapshot.State == 5)
				{
					list.Add("lazer：已连接选歌；实际场地在开局加载后核验。");
				}
				else
				{
					LayoutReadiness.RequireFresh(snapshot, Stopwatch.GetTimestamp(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), 0L, 0L);
					Playfield playfield = ((snapshot.Client == GameClientKind.Lazer) ? ClientAdapters.For(snapshot.Client).ReadField(window, snapshot) : Playfield.Read(window, settings.CalibrationEnabled ? settings.Calibration : null, snapshot.Display, windowDisplayObservation));
					layoutDiagnostic = layoutDiagnostic with
					{
						Viewport = playfield.Geometry,
						Source = playfield.Source
					};
					if (playfield.OverrideInvalidated)
					{
						settings = settings with
						{
							CalibrationEnabled = false
						};
						runner.Calibration = null;
						SaveSettings();
					}
					ViewportGeometry geometry = playfield.Geometry;
					list.Add($"最终视口：{geometry.Width:0}×{geometry.Height:0} @ ({geometry.X:0},{geometry.Y:0}) · {playfield.Source}");
					SupportedDisplay.Require(geometry);
					AppLog.Info("environment-check", "Connected; viewport verified", layoutDiagnostic);
				}
			}
		}
		catch (Exception ex)
		{
			if ((object)layoutDiagnostic == null)
			{
				layoutDiagnostic = LayoutDiagnostic.Capture(client, null, "environment-check");
			}
			string text = AppLog.Fault(ex, "environment-check", layoutDiagnostic);
			list.Add("游戏／权限／视口：" + ResultStore.Redact(ex.Message));
			Notify("环境检查未通过", ex.Message + " 故障编号：" + text, NoticeKind.Warning);
		}
		list.Add("界面材质：" + backdropSource);
		list.Add($"窗口拖动：Windows 原生标题区 · {moveSessions} 次 · 采样最大间隔 {moveMaxIntervalMs:F1}ms（非帧率）");
		list.Add("界面动效：" + (settings.UiAnimations ? "开启（独立于 Windows 动画设置）" : "关闭"));
		GameSnapshot snapshot2 = client.Snapshot;
		list.Add("谱面库：" + (Directory.Exists(songsPath.Text) ? $"{library.Count} 张" : "请选择有效目录"));
		list.Add("tosu：" + ((client.Connected && snapshot2.Received != 0L && Stopwatch.GetElapsedTime(snapshot2.Received).TotalMilliseconds < 1000.0) ? "数据新鲜" : "未连接或数据过期，检查服务"));
		list.Add("输入设置：" + PointerGuidance.Settings(snapshot2, defaultControl));
		string text3;
		if (snapshot2.Client == GameClientKind.Lazer)
		{
			bool? tabletEnabled = snapshot2.TabletEnabled;
			string text2 = ((!tabletEnabled.HasValue) ? "lazer 平板状态未读取" : ((!tabletEnabled.GetValueOrDefault()) ? "lazer 内置平板已关闭；外部驱动仍可能输出" : ((snapshot2.TabletConnected == false) ? "lazer 平板处理器已启用，当前无连接设备" : ((!snapshot2.TabletConnected.GetValueOrDefault()) ? "lazer 平板设备状态未确认；自动移动前请关闭内置平板" : "lazer 内置平板已连接；自动移动前请在设置→输入中关闭"))));
			text3 = text2;
		}
		else
		{
			text3 = PointerDevices.Observe();
		}
		list.Add("指针来源：" + text3);
		list.Add("数位板：自动移动期间将笔移出板面；连续落点偏离会停止输入。");
		list.Add("输入监护：开打前启动并核验；停止键 F12");
		checks.Text = string.Join("\n", list);
		return Task.CompletedTask;
	}

	private Task ExportDiagnostics()
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = "ZIP|*.zip",
			FileName = "AutOsu-diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"
		};
		if (!saveFileDialog.ShowDialog(this).GetValueOrDefault())
		{
			return Task.CompletedTask;
		}
		WriteDiagnostics(saveFileDialog.FileName);
		Write("脱敏诊断包已保存；不会自动上传。");
		return Task.CompletedTask;
	}

	private void WriteDiagnostics(string path)
	{
		string text = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
		try
		{
			using (FileStream stream = new FileStream(text, FileMode.CreateNew))
			{
				using ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Create);
				using StreamWriter streamWriter = new StreamWriter(zipArchive.CreateEntry("environment.json").Open());
				streamWriter.Write(JsonSerializer.Serialize(new
				{
					Version = AppVersion.Display,
					Windows = Environment.OSVersion.VersionString,
					Architecture = RuntimeInformation.ProcessArchitecture.ToString(),
					Checks = ResultStore.Redact(checks.Text),
					SessionId = AppLog.Current?.SessionId,
					Recent = AppLog.Current?.MemorySnapshot(),
					Mode = defaultMode.ToString(),
					Queue = queue.Select((QueueItem q) => new { q.Id, q.Mode, q.Accuracy, q.ModsText, q.Completed }),
					Log = ResultStore.Redact(log.Text)
				}, App.JsonOptions));
			}
			if (File.Exists(path))
			{
				File.Replace(text, path, null);
			}
			else
			{
				File.Move(text, path);
			}
		}
		finally
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
		}
	}

	private void RefreshGameInstances()
	{
		if (execution == null)
		{
			int? previous = (gameInstances.SelectedItem as RunningGame)?.Id;
			RunningGame[] array = GameConnection.List();
			gameInstances.SelectionChanged -= OnGameSelection;
			gameInstances.ItemsSource = array;
			gameInstances.SelectedItem = array.FirstOrDefault((RunningGame g) => g.Id == previous) ?? ((array.Length == 1) ? array[0] : null);
			gameInstances.SelectionChanged -= OnGameSelection;
			gameInstances.SelectionChanged += OnGameSelection;
			OnGameSelection(null, null);
			if (array.Length == 0)
			{
				state.Text = "未找到游戏；请自行启动 osu! 并进入单人选歌。";
			}
			else if (array.Length > 1 && gameInstances.SelectedItem == null)
			{
				state.Text = "检测到多个游戏实例，请在路径与状态中选择。";
			}
		}
	}

	private void OnGameSelection(object? sender, SelectionChangedEventArgs e)
	{
		if (execution == null)
		{
			RunningGame runningGame = gameInstances.SelectedItem as RunningGame;
			if (sender == gameInstances)
			{
				explicitlySelectedGame = runningGame?.Id;
			}
			osuPath.Text = runningGame?.Path ?? "";
			runner.GameProcessId = runningGame?.Id;
		}
	}

	private void ValidateConnectedGame(bool requireState = true)
	{
		if (!runner.GameProcessId.HasValue)
		{
			RefreshGameInstances();
		}
		using (GameConnection.Require(runner.GameProcessId, osuPath.Text))
		{
			if (requireState && client.Snapshot.State != 5)
			{
				throw new InvalidOperationException("请先进入单人选歌界面，再运行队列。");
			}
		}
	}

	private DataGridColumn ModsColumn()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(Button));
		frameworkElementFactory.SetBinding(ContentControl.ContentProperty, new Binding("ModsText")
		{
			TargetNullValue = "无"
		});
		frameworkElementFactory.SetValue(FrameworkElement.ToolTipProperty, "点击只编辑这一项的 Mods");
		frameworkElementFactory.AddHandler(ButtonBase.ClickEvent, (RoutedEventHandler)delegate(object sender, RoutedEventArgs e)
		{
			if (execution == null && ((FrameworkElement)sender).DataContext is QueueItem selectedItem)
			{
				queueGrid.SelectedItems.Clear();
				queueGrid.SelectedItem = selectedItem;
				SyncQueuePanel();
				settingsTabs.SelectedIndex = 1;
				modSelector.BringIntoView();
				e.Handled = true;
			}
		});
		return new DataGridTemplateColumn
		{
			Header = "Mods",
			CellTemplate = new DataTemplate
			{
				VisualTree = frameworkElementFactory
			},
			Width = 85.0
		};
	}

	private UIElement LibraryControls()
	{
		StackPanel stackPanel = new StackPanel();
		StackPanel stackPanel2 = new StackPanel();
		Range(stackPanel2, "Stars", "原始星级 ★");
		Range(stackPanel2, "Duration", "时长 / 秒");
		Range(stackPanel2, "Bpm", "BPM");
		stackPanel.Children.Add(stackPanel2);
		StackPanel stackPanel3 = new StackPanel();
		Range(stackPanel3, "AR", "AR");
		Range(stackPanel3, "OD", "OD");
		Range(stackPanel3, "CS", "CS");
		stackPanel.Children.Add(new Expander
		{
			Header = "更多难度筛选 · 无 Mod",
			Content = stackPanel3,
			Margin = new Thickness(0.0, 2.0, 0.0, 4.0)
		});
		stackPanel.Children.Add(unknown);
		unknown.Checked += delegate
		{
			ApplyFilter();
		};
		unknown.Unchecked += delegate
		{
			ApplyFilter();
		};
		(string, string)[] array = new(string, string)[5]
		{
			("Title", "标题"),
			("Stars", "原始星级"),
			("Duration", "时长"),
			("Bpm", "BPM"),
			("Recent", "最近发现")
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (tag, text) = array[i];
			sort.Items.Add(new ComboBoxItem
			{
				Tag = tag,
				Content = "排序 · " + text
			});
		}
		sort.SelectedIndex = 0;
		sort.SelectionChanged += delegate
		{
			ApplyFilter();
		};
		DockPanel dockPanel = new DockPanel();
		Button element = Button("清空筛选", delegate
		{
			RestoreFilter(new LibraryFilter());
			return Task.CompletedTask;
		});
		DockPanel.SetDock(element, Dock.Right);
		dockPanel.Children.Add(element);
		dockPanel.Children.Add(sort);
		stackPanel.Children.Add(dockPanel);
		filterError.Foreground = Brushes.Firebrick;
		filterError.Visibility = Visibility.Collapsed;
		stackPanel.Children.Add(filterError);
		stackPanel.Children.Add(filterStatus);
		return stackPanel;
	}

	private void Range(Panel parent, string key, string label)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(90.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(22.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.Children.Add(new TextBlock
		{
			Text = label,
			VerticalAlignment = VerticalAlignment.Center
		});
		TextBox textBox = Entry("");
		TextBox textBox2 = Entry("");
		Thickness padding = (textBox2.Padding = new Thickness(5.0, 3.0, 5.0, 3.0));
		textBox.Padding = padding;
		textBox.ToolTip = "下限；空白表示不限";
		textBox2.ToolTip = "上限；空白表示不限";
		Grid.SetColumn(textBox, 1);
		grid.Children.Add(textBox);
		TextBlock element = new TextBlock
		{
			Text = "–",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid.SetColumn(element, 2);
		grid.Children.Add(element);
		Grid.SetColumn(textBox2, 3);
		grid.Children.Add(textBox2);
		ranges.Add(key, (textBox, textBox2));
		textBox.TextChanged += delegate
		{
			ApplyFilter();
		};
		textBox2.TextChanged += delegate
		{
			ApplyFilter();
		};
		parent.Children.Add(grid);
	}

	private void ApplyFilter()
	{
		if (!restoringFilter && ranges.Count >= 6)
		{
			try
			{
				filter = new LibraryFilter
				{
					Search = search.Text,
					Stars = Read("Stars"),
					Duration = Read("Duration"),
					Bpm = Read("Bpm"),
					AR = Read("AR"),
					OD = Read("OD"),
					CS = Read("CS"),
					IncludeUnknown = unknown.IsChecked.GetValueOrDefault(),
					Sort = (((string)((ComboBoxItem)sort.SelectedItem)?.Tag) ?? "Title")
				};
				filterError.Text = "";
				filterError.Visibility = Visibility.Collapsed;
			}
			catch (ArgumentException ex)
			{
				filterError.Text = ex.Message;
				filterError.Visibility = Visibility.Visible;
				filter = filter with
				{
					Stars = new NumericRange(1.0, 0.0)
				};
			}
			ICollectionView defaultView = CollectionViewSource.GetDefaultView(library);
			using (defaultView.DeferRefresh())
			{
				defaultView.SortDescriptions.Clear();
				string propertyName = filter.Sort switch
				{
					"Stars" => "Metadata.OriginalStars", 
					"Duration" => "DurationSeconds", 
					"Bpm" => "Metadata.BpmMin", 
					"Recent" => "Metadata.FirstSeen", 
					_ => "Map.Title", 
				};
				defaultView.SortDescriptions.Add(new SortDescription(propertyName, (filter.Sort == "Recent") ? ListSortDirection.Descending : ListSortDirection.Ascending));
			}
			defaultView.Refresh();
			filterStatus.Text = $"显示 {library.Count(filter.Matches)} / {library.Count} 张 · 无 Mod 数据";
		}
		NumericRange Read(string key)
		{
			string key2 = key;
			(TextBox Low, TextBox High) tuple = ranges[key2];
			TextBox item = tuple.Low;
			TextBox item2 = tuple.High;
			NumericRange numericRange = new NumericRange(Parse(item), Parse(item2));
			if (!numericRange.Valid)
			{
				throw new ArgumentException(key2 + "：下限不能大于上限。");
			}
			return numericRange;
			double? Parse(TextBox box)
			{
				if (!string.IsNullOrWhiteSpace(box.Text))
				{
					if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !double.IsFinite(result) || !(result >= 0.0))
					{
						throw new ArgumentException(key2 + "：请输入非负数或留空。");
					}
					return result;
				}
				return null;
			}
		}
	}

	private void RestoreFilter(LibraryFilter value)
	{
		LibraryFilter value2 = value;
		restoringFilter = true;
		try
		{
			search.Text = value2.Search;
			unknown.IsChecked = value2.IncludeUnknown;
			(string, NumericRange)[] array = new(string, NumericRange)[6]
			{
				("Stars", value2.Stars),
				("Duration", value2.Duration),
				("Bpm", value2.Bpm),
				("AR", value2.AR),
				("OD", value2.OD),
				("CS", value2.CS)
			};
			for (int j = 0; j < array.Length; j++)
			{
				var (key, numericRange) = array[j];
				ranges[key].Low.Text = numericRange.Min?.ToString(CultureInfo.InvariantCulture) ?? "";
				ranges[key].High.Text = numericRange.Max?.ToString(CultureInfo.InvariantCulture) ?? "";
			}
			sort.SelectedItem = sort.Items.Cast<ComboBoxItem>().FirstOrDefault((ComboBoxItem i) => (string)i.Tag == value2.Sort) ?? sort.Items[0];
		}
		finally
		{
			restoringFilter = false;
		}
		ApplyFilter();
	}

	private async Task Scan()
	{
		if (scanning || execution != null)
		{
			return;
		}
		if (!Directory.Exists(settings.Songs))
		{
			throw new DirectoryNotFoundException("Songs 文件夹不存在。");
		}
		LocalSettings scanSettings = settings;
		GameClientKind scanClient = settings.Client;
		scanCancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
		CancellationToken scanToken = scanCancellation.Token;
		scanning = true;
		string selected = (libraryGrid.SelectedItem as LibraryEntry)?.Map.FilePath;
		Dictionary<string, LibraryEntry> old = library.ToDictionary<LibraryEntry, string>((LibraryEntry e) => e.Map.FilePath, StringComparer.OrdinalIgnoreCase);
		Dictionary<string, DateTimeOffset> seen = ReadJson<Dictionary<string, DateTimeOffset>>(ClientFile("library-first-seen.json")) ?? new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
		try
		{
			state.Text = "正在刷新谱面库…";
			filterStatus.Text = "正在扫描谱面文件…";
			LazerIndexResponse lazerIndexResponse = ((scanClient != GameClientKind.Lazer) ? null : (await LazerLibrary.Read(scanSettings.Songs, scanToken)));
			LazerIndexResponse lazerIndex = lazerIndexResponse;
			if (((object)lazerIndex != null && lazerIndex.Skipped > 0) || (lazerIndex?.Truncated ?? false))
			{
				Notify("谱面索引部分可用", $"跳过 {lazerIndex.Skipped} 行；" + (lazerIndex.Truncated ? "已达容量上限，列表不完整。" : "其他有效谱面已保留。"), NoticeKind.Warning);
			}
			(List<LibraryEntry>, List<string>) tuple = await Task.Run(delegate
			{
				List<LibraryEntry> list = new List<LibraryEntry>();
				List<string> list2 = new List<string>();
				StarDatabase db = null;
				if (scanClient != GameClientKind.Lazer)
				{
					try
					{
						db = StarDatabase.Read(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(scanSettings.OsuExecutable), "osu!.db"));
					}
					catch (Exception ex2) when (((ex2 is IOException || ex2 is InvalidDataException || ex2 is FormatException || ex2 is NotSupportedException || ex2 is ArgumentException) ? 1 : 0) != 0)
					{
						list2.Add("Star database: " + ex2.Message);
					}
				}
				Dictionary<string, LazerIndexRow> dictionary = lazerIndex?.Maps.ToDictionary<LazerIndexRow, string>((LazerIndexRow r) => LazerLibrary.FilePath(scanSettings.Songs, r), StringComparer.OrdinalIgnoreCase);
				string[] files = dictionary?.Keys.ToArray() ?? Directory.GetFiles(scanSettings.Songs, "*.osu", SearchOption.AllDirectories);
				for (int i = 0; i < files.Length; i++)
				{
					scanToken.ThrowIfCancellationRequested();
					try
					{
						Beatmap beatmap = ClientRules.Read(files[i], Mods.None, scanClient);
						LibraryEntry libraryEntry2 = LibraryEntry.Create(beatmap, db, seen.GetValueOrDefault(beatmap.FilePath, DateTimeOffset.UtcNow));
						if (dictionary != null)
						{
							LazerIndexRow lazerIndexRow = dictionary[files[i]];
							if (!beatmap.Hash.Equals(lazerIndexRow.Md5, StringComparison.OrdinalIgnoreCase))
							{
								throw new IOException("lazer 索引与谱面 MD5 不匹配。");
							}
							libraryEntry2 = new LibraryEntry(beatmap, libraryEntry2.Metadata with
							{
								OriginalStars = lazerIndexRow.Stars,
								StarSource = "lazer-client.realm"
							});
						}
						list.Add(libraryEntry2);
					}
					catch (Exception ex3) when (((ex3 is IOException || ex3 is InvalidDataException || ex3 is FormatException || ex3 is NotSupportedException || ex3 is ArgumentException || ex3 is IndexOutOfRangeException) ? 1 : 0) != 0)
					{
						list2.Add(System.IO.Path.GetFileName(files[i]) + ": " + ex3.Message);
					}
					if (i % 25 == 0)
					{
						int progress = i + 1;
						base.Dispatcher.BeginInvoke((Action)delegate
						{
							if (!scanToken.IsCancellationRequested)
							{
								state.Text = $"刷新谱面库 {progress}/{files.Length}…";
								filterStatus.Text = $"扫描 {progress}/{files.Length}…";
							}
						});
					}
				}
				return (entries: list, errors: list2);
			}, scanToken);
			int value = tuple.Item1.Count((LibraryEntry e) => !old.ContainsKey(e.Map.FilePath));
			LibraryEntry value3;
			int value2 = tuple.Item1.Count((LibraryEntry e) => old.TryGetValue(e.Map.FilePath, out value3) && value3.Map.Hash != e.Map.Hash);
			library.Clear();
			foreach (LibraryEntry item in tuple.Item1)
			{
				library.Add(item);
				seen[item.Map.FilePath] = item.Metadata.FirstSeen;
			}
			foreach (QueueItem row in queue)
			{
				LibraryEntry libraryEntry = library.FirstOrDefault((LibraryEntry e) => string.Equals(e.Map.FilePath, row.Map.FilePath, StringComparison.OrdinalIgnoreCase));
				row.FileIssue = (((object)libraryEntry == null) ? "文件缺失，请恢复后重新规划" : ((libraryEntry.Map.Hash != row.Map.Hash) ? "文件已变化，请重新规划" : null));
				if (row.FileIssue == null && (object)libraryEntry != null)
				{
					row.OriginalStars = libraryEntry.Metadata.OriginalStars;
					if (row.Map.Objects.Count == 0)
					{
						row.Map = libraryEntry.Map;
					}
				}
				if (row.FileIssue != null)
				{
					row.Limits = row.FileIssue;
					row.Estimate = "待重新规划";
				}
			}
			queueGrid.Items.Refresh();
			ApplyFilter();
			libraryGrid.SelectedItem = library.FirstOrDefault((LibraryEntry e) => string.Equals(e.Map.FilePath, selected, StringComparison.OrdinalIgnoreCase));
			WriteJson(ClientFile("library-first-seen.json"), seen);
			WriteJson(ClientFile("library-metadata.json"), library.Select((LibraryEntry e) => e.Metadata).ToArray());
			state.Text = $"刷新完成 · {library.Count} 张 · 新增 {value} · 修改 {value2} · 失效 {old.Keys.Count((string p) => !library.Any((LibraryEntry e) => e.Map.FilePath == p))} · 未支持/错误 {tuple.Item2.Count}";
			Notify((tuple.Item2.Count > 0) ? "谱面库已刷新，部分数据不可用" : "谱面库已刷新", $"共 {library.Count} 张 · 新增 {value} 张" + ((tuple.Item2.Count > 0) ? "；详情在路径与服务状态。" : "。"), (tuple.Item2.Count <= 0) ? NoticeKind.Success : NoticeKind.Warning);
			if (tuple.Item2.Count > 0)
			{
				string text = AppLog.Fault(new IOException("谱面扫描部分数据不可用"), "library-scan", new
				{
					Count = tuple.Item2.Count,
					Errors = tuple.Item2.Take(128).ToArray()
				});
				Write("扫描错误已记录，故障编号：" + text);
				SessionLog current2 = AppLog.Current;
				if (current2 != null)
				{
					await current2.FlushAsync();
				}
			}
		}
		catch (OperationCanceledException)
		{
			ApplyFilter();
			state.Text = "扫描已取消，保留现有谱面库。";
			Notify("扫描已取消", "已保留现有谱面库和队列。");
		}
		finally
		{
			scanning = false;
			scanCancellation?.Dispose();
			scanCancellation = null;
		}
	}

	private async Task ReplanSelected()
	{
		QueueItem[] array = SelectedRows();
		if (array.Length == 0)
		{
			throw new InvalidOperationException("先选择队列项。");
		}
		QueueItem[] array2 = array;
		foreach (QueueItem row in array2)
		{
			await ReplanOne(row);
		}
	}

	private async Task ReplanOne(QueueItem row)
	{
		QueueItem row2 = row;
		LibraryEntry entry = library.FirstOrDefault((LibraryEntry e) => string.Equals(e.Map.FilePath, row2.Map.FilePath, StringComparison.OrdinalIgnoreCase)) ?? throw new IOException("文件缺失，请先刷新谱面库。");
		QueueRequest request = new QueueRequest(entry.Map.FilePath, QueueItem.ParseMods(row2.ModsText), row2.Accuracy, entry.Map.Hash, defaultMode)
		{
			Client = entry.Map.Client,
			OriginalStars = entry.Metadata.OriginalStars,
			Control = defaultControl,
			KeysOnlyTargetEnabled = keysOnlyTarget.IsChecked.GetValueOrDefault(),
			KeysOnlyDelayMsReal = ((defaultControl == ControlMode.KeysOnly) ? ReadKeysOnlyDelay() : validKeysOnlyDelayMs),
			KeysOnlyJitterDirection = defaultKeysOnlyDirection,
			KeysOnlyJitterShape = defaultKeysOnlyShape,
			KeysOnlyJitterPeakMsReal = defaultKeysOnlyPeakMs,
			KeysOnlyTailLiftMsReal = defaultKeysOnlyTailLiftMs,
			KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs,
			KeysOnlyFallbackMsReal = defaultKeysOnlyFallbackMs,
			KeysOnlyFallbackMaxMsReal = defaultKeysOnlyFallbackMaxMs,
			KeysOnlyHoldMsReal = defaultKeysOnlyHoldMs,
			KeysOnlyHoldPeakMsReal = defaultKeysOnlyHoldPeakMs,
			KeysOnlyManualSpinner = defaultKeysOnlyManualSpinner,
			HitKeyUsage = defaultHitKeyUsage,
			CustomHitKeys = customHitKeys,
			HitKeyFirst = hitKeyFirst.Text.Trim(),
			HitKeySecond = hitKeySecond.Text.Trim()
		};
		ExecutionPolicy.Validate(request.Control, request.Mods);
		if (request.Control == ControlMode.KeysOnly)
		{
			if (request.KeysOnlyTargetEnabled && ReadAccuracyPolicy().Randomize)
			{
				throw new InvalidOperationException("随机目标在每首实际规划前抽取，请运行队列后查看本首目标。");
			}
			KeysOnlyPlan keysOnlyPlan = await Task.Run(() => KeysOnlyPlanner.Build(ClientRules.Read(request.FilePath, request.Mods, request.Client), request.Mods, request.KeysOnlyTargetEnabled ? new double?(request.TargetAccuracy) : null, new KeysOnlyJitter(request.KeysOnlyDelayMsReal, 0, request.KeysOnlyJitterDirection, request.KeysOnlyJitterShape, request.KeysOnlyJitterPeakMsReal, request.KeysOnlyEarlyMsReal, request.KeysOnlyDelayMsReal), HitKeyUsage.Alternate, ((request.KeysOnlyTailLiftMsReal > 0.0 || request.KeysOnlyTailLateMsReal > 0.0) ? new KeysOnlyTailLift(request.KeysOnlyTailLiftMsReal, 0, request.KeysOnlyTailLateMsReal) : null), (request.KeysOnlyHoldMsReal > 20.0) ? new KeysOnlyHold(request.KeysOnlyHoldMsReal, 0, request.KeysOnlyHoldPeakMsReal) : null, request.KeysOnlyManualSpinner, request.KeysOnlyFallbackMsReal, request.KeysOnlyFallbackMaxMsReal));
			if (execution != null || scanning || !queue.Contains(row2) || defaultControl != request.Control || validKeysOnlyDelayMs != request.KeysOnlyDelayMsReal || defaultKeysOnlyDirection != request.KeysOnlyJitterDirection || defaultKeysOnlyShape != request.KeysOnlyJitterShape || defaultKeysOnlyPeakMs != request.KeysOnlyJitterPeakMsReal || defaultKeysOnlyTailLiftMs != request.KeysOnlyTailLiftMsReal || defaultKeysOnlyEarlyMs != request.KeysOnlyEarlyMsReal || defaultKeysOnlyTailLateMs != request.KeysOnlyTailLateMsReal || defaultKeysOnlyHoldMs != request.KeysOnlyHoldMsReal || defaultKeysOnlyHoldPeakMs != request.KeysOnlyHoldPeakMsReal || defaultKeysOnlyManualSpinner != request.KeysOnlyManualSpinner || keysOnlyTarget.IsChecked.GetValueOrDefault() != request.KeysOnlyTargetEnabled || defaultHitKeyUsage != request.HitKeyUsage || customHitKeys != request.CustomHitKeys || hitKeyFirst.Text.Trim() != request.HitKeyFirst || hitKeySecond.Text.Trim() != request.HitKeySecond || row2.Accuracy != request.TargetAccuracy || (request.KeysOnlyTargetEnabled && ReadAccuracyPolicy().Randomize) || QueueItem.ParseMods(row2.ModsText) != request.Mods)
			{
				throw new InvalidOperationException("规划期间设置已改变，请重新规划。");
			}
			if (keysOnlyPlan.Map.Hash != entry.Map.Hash)
			{
				throw new IOException("文件再次变化，请刷新。");
			}
			row2.Map = entry.Map;
			row2.FileIssue = null;
			row2.KeysOnlyTargetEnabled = request.KeysOnlyTargetEnabled;
			row2.RunTarget = keysOnlyPlan.Accuracy?.Target;
			row2.Estimate = "不适用";
			row2.Limits = (((object)keysOnlyPlan.Accuracy == null) ? "RX 式触发 · 无需手动混按击打键" : "圆圈时序动态调整，实际取决于你的移动；详见运行日志");
			TextBlock textBlock = estimate;
			KeysOnlyAccuracyPlan accuracy = keysOnlyPlan.Accuracy;
			textBlock.Text = (((object)accuracy != null) ? $"仅按键 · 动态目标 {accuracy.Target:F1}% · 实际取决于你的移动" : "你来移动 · 软件按键 · 尽力命中");
			queueGrid.Items.Refresh();
			SaveWorkspace();
		}
		else if (request.Control == ControlMode.AimOnly)
		{
			AimOnlyPlan aimOnlyPlan = await Task.Run(() => AimOnlyPlanner.Build(ClientRules.Read(request.FilePath, request.Mods, request.Client), request.Mods, lifetime.Token, entry.Metadata.OriginalStars));
			if (execution != null || scanning || !queue.Contains(row2) || defaultControl != request.Control || validKeysOnlyDelayMs != request.KeysOnlyDelayMsReal || QueueItem.ParseMods(row2.ModsText) != request.Mods)
			{
				throw new InvalidOperationException("规划期间操作方式或队列已改变，请重新规划。");
			}
			if (aimOnlyPlan.Map.Hash != entry.Map.Hash)
			{
				throw new IOException("文件再次变化，请刷新。");
			}
			row2.Map = entry.Map;
			row2.FileIssue = null;
			row2.RunTarget = null;
			row2.Estimate = "不适用";
			row2.Limits = ((aimOnlyPlan.Limits.Count > 0) ? $"运动限制 {aimOnlyPlan.Limits.Count} 项" : "共享人手风格 · 尽量完整跟随滑条");
			estimate.Text = "软件移动 · 你来按键";
			queueGrid.Items.Refresh();
			SaveWorkspace();
		}
		else if (!ExecutionPolicy.SoftwareInput(request.Mods))
		{
			Beatmap beatmap = ClientRules.Read(request.FilePath, request.Mods, request.Client);
			if (beatmap.Hash != entry.Map.Hash)
			{
				throw new IOException("文件再次变化，请刷新谱面库。");
			}
			row2.Map = beatmap;
			row2.FileIssue = null;
			row2.RunTarget = null;
			row2.Estimate = "不适用";
			row2.Limits = ExecutionPolicy.Description(request.Mods);
			estimate.Text = row2.Limits + " · 不生成轨迹和准确度估计";
			queueGrid.Items.Refresh();
			SaveWorkspace();
		}
		else
		{
			if (ReadAccuracyPolicy().Randomize && defaultMode == AimMode.Human)
			{
				throw new InvalidOperationException("随机目标在每首实际规划前抽取，请运行队列后查看本首估计。");
			}
			PlayPlan playPlan = await Task.Run(() => Planner.Build(ClientRules.Read(request.FilePath, request.Mods, request.Client), request.Mods, profile, request.TargetAccuracy, request.Mode, lifetime.Token, entry.Metadata.OriginalStars, request.HitKeyUsage));
			if (execution != null || scanning || !queue.Contains(row2) || defaultControl != request.Control || validKeysOnlyDelayMs != request.KeysOnlyDelayMsReal || defaultMode != request.Mode || row2.Mode != request.Mode || row2.Accuracy != request.TargetAccuracy || defaultHitKeyUsage != request.HitKeyUsage || customHitKeys != request.CustomHitKeys || hitKeyFirst.Text.Trim() != request.HitKeyFirst || hitKeySecond.Text.Trim() != request.HitKeySecond || QueueItem.ParseMods(row2.ModsText) != request.Mods)
			{
				throw new InvalidOperationException("规划期间队列或设置已改变，已丢弃旧估计；请重新规划。");
			}
			if (playPlan.Map.Hash != entry.Map.Hash)
			{
				throw new IOException("文件再次变化，请刷新谱面库。");
			}
			row2.Map = entry.Map;
			row2.FileIssue = null;
			row2.Estimate = $"{playPlan.EstimatedAccuracy:F2}%";
			row2.Limits = string.Join("；", playPlan.AccuracyLimitReasons);
			queueGrid.Items.Refresh();
			estimate.Text = $"目标 {playPlan.TargetAccuracy:F2}% · 估计 {playPlan.EstimatedAccuracy:F2}% · " + ((playPlan.Mode == AimMode.Human) ? "人手自适应" : "机械模式");
			SaveWorkspace();
		}
	}

	private void RefreshLogLocation()
	{
		if (!base.Dispatcher.CheckAccess())
		{
			base.Dispatcher.BeginInvoke(new Action(RefreshLogLocation));
			return;
		}
		TextBlock textBlock = logLocation;
		SessionLog current = AppLog.Current;
		object text;
		if (current == null)
		{
			text = "离线检查：不创建运行日志。";
		}
		else
		{
			string directoryPath = current.DirectoryPath;
			text = ((directoryPath != null) ? ((current.IsFallback ? "日志（备用）：" : "日志：") + directoryPath) : "日志暂存内存；目录不可写，禁止开始新一局。");
		}
		textBlock.Text = (string)text;
		logLocation.TextWrapping = TextWrapping.Wrap;
	}

	private void OnLogStorageChanged()
	{
		if (base.Dispatcher.HasShutdownStarted)
		{
			return;
		}
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			RefreshLogLocation();
			SessionLog current = AppLog.Current;
			if (current != null && !current.Available)
			{
				Notify("日志无法写入", "诊断暂存内存，禁止开始新一局；请检查磁盘权限与空间。", NoticeKind.Error);
			}
			else
			{
				current = AppLog.Current;
				if (current != null && current.IsFallback)
				{
					Notify("日志已切换备用目录", "软件目录不可写；点击打开日志文件夹查看实际位置。", NoticeKind.Warning);
				}
			}
		});
	}

	private async Task OpenLogs()
	{
		SessionLog log = AppLog.Current;
		if (log == null)
		{
			throw new InvalidOperationException("日志尚未初始化。");
		}
		await log.FlushAsync();
		RefreshLogLocation();
		string directoryPath = log.DirectoryPath;
		if (directoryPath == null || !Directory.Exists(directoryPath))
		{
			throw new InvalidOperationException("日志目录不可写，诊断暂存在内存，请检查磁盘权限与空间。");
		}
		Process.Start(new ProcessStartInfo(directoryPath)
		{
			UseShellExecute = true
		});
	}

	public MainWindow(bool rendering = false)
	{
		MainWindow mainWindow = this;
		this.rendering = rendering;
		settings = ReadJson<LocalSettings>("settings.json") ?? new LocalSettings();
		workspaceClient = settings.Client;
		modSelector.SetClient(workspaceClient);
		settings = settings with
		{
			Overlay = (settings.Overlay ?? new OverlayOptions())
		};
		osuPath = Entry(settings.OsuExecutable);
		songsPath = Entry(settings.Songs);
		port = Entry(settings.Port.ToString(CultureInfo.InvariantCulture));
		precisePoll = Entry(settings.PrecisePollRateMs.ToString(CultureInfo.InvariantCulture));
		base.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Autosu;component/Assets/Autosu.ico"));
		ConfigureChrome();
		base.Title = "AutOsu";
		base.Width = 1280.0;
		base.Height = 850.0;
		base.MinWidth = 760.0;
		base.MinHeight = 640.0;
		base.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI");
		base.FontSize = 13.0;
		base.UseLayoutRounding = true;
		base.Background = new SolidColorBrush(Color.FromRgb(214, 239, 226));
		base.Foreground = Ink;
		runner = new QueueRunner(client)
		{
			RequireOffline = settings.RequireOffline,
			DetailedDiagnostics = settings.DetailedDiagnostics,
			Calibration = (settings.CalibrationEnabled ? settings.Calibration : null)
		};
		runner.CalibrationInvalidated += delegate
		{
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow.settings = mainWindow.settings with
				{
					CalibrationEnabled = false
				};
				mainWindow.SaveSettings();
			});
		};
		precisePoll.LostFocus += delegate
		{
			mainWindow.TrySaveSettings();
		};
		base.Closed += delegate
		{
			mainWindow.TrySaveSettings();
		};
		offlineOnly.IsChecked = settings.RequireOffline;
		offlineOnly.Checked += delegate
		{
			mainWindow.UpdateSessionMode();
		};
		offlineOnly.Unchecked += delegate
		{
			mainWindow.UpdateSessionMode();
		};
		UpdateSessionMode();
		runner.Planned += delegate(int i, PlayPlan plan)
		{
			PlayPlan plan4 = plan;
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow.estimate.Text = $"目标 {plan4.TargetAccuracy:F2}% · 估计 {plan4.EstimatedAccuracy:F2}% · " + ((plan4.Mode == AimMode.Human) ? "人手自适应" : "机械模式") + (plan4.AccuracyTargetLimited ? " · 预检未达目标，详见报告" : "");
				if (i < mainWindow.activeRows.Count)
				{
					QueueItem queueItem6 = mainWindow.activeRows[i];
					if (queueItem6 != null)
					{
						queueItem6.RunTarget = plan4.TargetAccuracy;
						queueItem6.Estimate = plan4.EstimatedAccuracy.ToString("F2") + "%";
						queueItem6.Limits = string.Join("；", plan4.AccuracyLimitReasons);
						mainWindow.queueGrid.Items.Refresh();
					}
				}
			});
		};
		runner.AimPlanned += delegate(int i, AimOnlyPlan plan)
		{
			AimOnlyPlan plan3 = plan;
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow.estimate.Text = "软件移动 · 你来按键 · 目标与估计不适用";
				if (i < mainWindow.activeRows.Count)
				{
					QueueItem queueItem5 = mainWindow.activeRows[i];
					if (queueItem5 != null)
					{
						queueItem5.RunTarget = null;
						queueItem5.Estimate = "不适用";
						queueItem5.Limits = ((plan3.Limits.Count > 0) ? $"运动限制 {plan3.Limits.Count} 项，详见报告" : "共享人手风格 · 尽量完整跟随滑条");
						mainWindow.queueGrid.Items.Refresh();
					}
				}
			});
		};
		runner.KeysPlanned += delegate(int i, KeysOnlyPlan plan)
		{
			KeysOnlyPlan plan2 = plan;
			mainWindow.Dispatcher.Invoke(delegate
			{
				TextBlock textBlock = mainWindow.estimate;
				KeysOnlyAccuracyPlan accuracy = plan2.Accuracy;
				textBlock.Text = (((object)accuracy != null) ? $"仅按键 · 动态目标 {accuracy.Target:F1}% · 实际取决于你的移动" : "你来移动 · 软件按键 · 尽力命中");
				if (i < mainWindow.activeRows.Count)
				{
					QueueItem queueItem4 = mainWindow.activeRows[i];
					if (queueItem4 != null)
					{
						queueItem4.RunTarget = plan2.Accuracy?.Target;
						queueItem4.Estimate = "不适用";
						queueItem4.Limits = (((object)plan2.Accuracy == null) ? "RX 式触发 · 无需手动混按击打键" : "按实际判定动态调整 · 不保证锁定准确度");
						mainWindow.queueGrid.Items.Refresh();
					}
				}
			});
		};
		runner.Monitoring += delegate(int i, Mods value)
		{
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow.estimate.Text = ExecutionPolicy.Description(value) + " · 目标准确度不适用";
				if (i < mainWindow.activeRows.Count)
				{
					QueueItem queueItem3 = mainWindow.activeRows[i];
					if (queueItem3 != null)
					{
						queueItem3.RunTarget = null;
						queueItem3.Estimate = "不适用";
						queueItem3.Limits = ExecutionPolicy.Description(value);
						mainWindow.queueGrid.Items.Refresh();
					}
				}
			});
		};
		AtomicStore.Notice = delegate(string message)
		{
			mainWindow.Write(message);
			mainWindow.Notify("配置恢复提示", message, NoticeKind.Warning);
		};
		ResultStore.Retried += OnResultRetried;
		runner.Warning += delegate(string message)
		{
			string message3 = message;
			mainWindow.Dispatcher.BeginInvoke((Action)delegate
			{
				mainWindow.Notify("人手轨迹提示", message3, NoticeKind.Warning);
			});
		};
		runner.Status += Write;
		client.Status += Write;
		runner.OverlayRunChanged += delegate(OverlayRunContext? context)
		{
			Volatile.Write(ref mainWindow.overlayRun, context);
		};
		runner.PreparationChanged += delegate(PreparationStage stage, string message)
		{
			string message2 = message;
			mainWindow.Dispatcher.BeginInvoke((Action)delegate
			{
				mainWindow.state.Text = message2;
				mainWindow.preparationSummary.Text = message2;
				if (mainWindow.runButton != null && mainWindow.execution != null)
				{
					Button button = mainWindow.runButton;
					button.Content = stage switch
					{
						PreparationStage.Planning => "正在规划…", 
						PreparationStage.Playing => "正在执行…", 
						PreparationStage.Selecting => "正在选图…", 
						PreparationStage.ConfirmingMods => "核对 Mods…", 
						PreparationStage.Starting => "正在开局…", 
						PreparationStage.NeedsAttention => "需要处理", 
						_ => "正在准备…", 
					};
				}
				var (headline, tone) = OverlayStatusText.Stage(stage);
				mainWindow.SetOverlayStatus(headline, message2, tone);
			});
		};
		runner.Finished += delegate(int i, RunResult result)
		{
			RunResult result2 = result;
			mainWindow.Dispatcher.Invoke(delegate
			{
				if (i < mainWindow.activeRows.Count)
				{
					QueueItem queueItem = mainWindow.activeRows[i];
					if (queueItem != null)
					{
						queueItem.Outcome = result2.Outcome;
						queueItem.Completed = result2.Successful;
						mainWindow.SaveWorkspaceAfterResult();
						if (result2.Control != 0)
						{
							queueItem.Estimate = "不适用";
							queueItem.RunTarget = ((result2.Control == ControlMode.KeysOnly && result2.KeysOnlyTargetEnabled) ? new double?(result2.TargetAccuracy) : null);
							QueueItem queueItem2 = queueItem;
							string limits = ((result2.Control != ControlMode.KeysOnly || !result2.KeysOnlyTargetEnabled) ? (((result2.Control == ControlMode.KeysOnly) ? "仅按键 · " : "仅瞄准 · ") + ((result2.ScoreAvailability == ResultAvailability.Verified) ? "已取得实际成绩" : "未取得成绩")) : (result2.KeysOnlyTargetStatus switch
							{
								"actual-all-300" => "仅按键 · 实际全 300", 
								"within-two-points" => "仅按键 · 实际在目标 ±2 个百分点内", 
								"outside-two-points" => "仅按键 · 实际偏离目标，详见日志", 
								"not-all-300" => "仅按键 · 实际未达全 300", 
								_ => "仅按键 · 未取得完整成绩", 
							}));
							queueItem2.Limits = limits;
						}
						else if (result2.Strategy != 0)
						{
							queueItem.Estimate = "不适用";
							queueItem.RunTarget = null;
							queueItem.Limits = ExecutionPolicy.Description(result2.Mods) + " · " + ((result2.ScoreAvailability == ResultAvailability.Verified) ? "已取得实际成绩" : "未取得成绩");
						}
						else if (result2.Mode == AimMode.Mechanical)
						{
							QueueItem queueItem2 = queueItem;
							queueItem2.Limits = result2.MechanicalStatus switch
							{
								"all-300" => "机械 · 实际全 300", 
								"at-least-98" => "机械 · 达到 98%，继续争取满分", 
								"below-98" => "机械 · 低于 98%", 
								_ => "机械 · 未验证", 
							};
						}
						else if (result2.TargetAccuracy == 100.0)
						{
							queueItem.Limits = ((result2.FullScoreStatus == "actual-all-300") ? "实际全 300" : ((result2.FullScoreStatus == "unverified") ? "未取得完整判定" : "实际未达全 300"));
						}
						KeysOnlyAccuracySummary? keysOnlyAccuracy = result2.KeysOnlyAccuracy;
						if ((object)keysOnlyAccuracy != null && keysOnlyAccuracy.FeedbackResetDetected)
						{
							queueItem.Limits += " · 判定计数已重置，动态目标已暂停";
						}
						mainWindow.queueGrid.Items.Refresh();
					}
				}
				mainWindow.overlayItemIndex = i + 1;
				mainWindow.SetOverlayStatus(result2.Successful ? "本曲完成" : "本曲结束", result2.Outcome, result2.Successful ? OverlayTone.Success : OverlayTone.Warning);
				MainWindow mainWindow2 = mainWindow;
				string obj = $"{result2.Strategy} · {result2.Outcome} · 实际准确度 ";
				double? actualAccuracy = result2.ActualAccuracy;
				object obj2;
				if (actualAccuracy.HasValue)
				{
					double valueOrDefault = actualAccuracy.GetValueOrDefault();
					obj2 = $"{valueOrDefault:F2}%";
				}
				else
				{
					obj2 = "未取得";
				}
				mainWindow2.Write(obj + (string?)obj2);
			});
		};
		pause.Checked += delegate
		{
			mainWindow.runner.PauseBetweenItems = true;
			mainWindow.SetOverlayStatus("队列暂停", "本张结束后暂停；F9 继续。", OverlayTone.Warning);
		};
		pause.Unchecked += delegate
		{
			mainWindow.runner.PauseBetweenItems = false;
			if (mainWindow.execution != null)
			{
				mainWindow.SetOverlayStatus("正在运行", "已取消曲间暂停。", OverlayTone.Active);
			}
		};
		base.Content = Layout();
		SyncQueuePanel();
		if (rendering)
		{
			string processPath = Environment.ProcessPath;
			if (processPath != null)
			{
				ApplyReleaseState(ReleaseIntegrity.Inspect(processPath), notify: false);
			}
		}
		if (!rendering)
		{
			SessionLog liveLog = AppLog.Current;
			if (liveLog != null)
			{
				liveLog.StorageChanged += OnLogStorageChanged;
				base.Closed += delegate
				{
					liveLog.StorageChanged -= mainWindow.OnLogStorageChanged;
				};
			}
		}
		base.SourceInitialized += delegate
		{
			mainWindow.RefreshVisualPreferences();
		};
		base.Activated += delegate
		{
			mainWindow.RefreshWelcome();
		};
		base.SizeChanged += delegate
		{
			mainWindow.ApplyCompactLayout(mainWindow.ActualHeight);
		};
		SystemParameters.StaticPropertyChanged += OnVisualPreferenceChanged;
		SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
		SystemEvents.PowerModeChanged += OnPowerChanged;
		state.Text = (settings.RequireOffline ? "等待准备 · 仅离线运行" : "等待准备 · 允许在线运行");
		base.Loaded += async delegate
		{
			if (rendering)
			{
				mainWindow.state.Text = "离线界面检查 · 不发送游戏输入";
			}
			else
			{
				mainWindow.RefreshLogLocation();
				SessionLog current = AppLog.Current;
				if (current != null && current.IsFallback)
				{
					mainWindow.Notify("日志使用备用目录", "软件目录不可写，已自动切换。路径与服务状态可打开实际日志文件夹。", NoticeKind.Warning);
				}
				else
				{
					current = AppLog.Current;
					if (current != null && !current.Available)
					{
						mainWindow.Notify("日志无法写入", "诊断暂存内存，已阻止开始新一局；请检查磁盘权限与空间。", NoticeKind.Error);
					}
				}
				mainWindow.keyMonitor = mainWindow.MonitorKeys();
				mainWindow.StartOverlay();
				mainWindow.client.Start(new Uri($"ws://127.0.0.1:{mainWindow.settings.Port}/"));
				await mainWindow.Guard(async delegate
				{
					mainWindow.RestoreWorkspace();
					await mainWindow.AutoDetect();
				});
				mainWindow.StartAutoDetection();
				mainWindow.RefreshReleaseTrustAsync();
			}
		};
		base.Closing += delegate
		{
			try
			{
				if (!rendering)
				{
					mainWindow.SaveWorkspace();
				}
			}
			catch (Exception ex)
			{
				AppLog.Fault(ex, "workspace-save-on-close");
				mainWindow.Write("工作区保存失败：" + ex.Message);
			}
			finally
			{
				mainWindow.Stop();
			}
			mainWindow.lifetime.Cancel();
			mainWindow.autoDetection.Stop();
			mainWindow.CloseOverlay();
		};
		base.Closed += async delegate
		{
			SystemParameters.StaticPropertyChanged -= mainWindow.OnVisualPreferenceChanged;
			SystemEvents.UserPreferenceChanged -= mainWindow.OnUserPreferenceChanged;
			SystemEvents.PowerModeChanged -= mainWindow.OnPowerChanged;
			ResultStore.Retried -= mainWindow.OnResultRetried;
			if (mainWindow.keyMonitor != null)
			{
				await mainWindow.keyMonitor;
			}
			await mainWindow.client.DisposeAsync();
			mainWindow.lifetime.Dispose();
		};
	}

	private void OnResultRetried(RunResult r)
	{
		RunResult r2 = r;
		QueueItem queueItem = queue.FirstOrDefault((QueueItem q) => q.Id == r2.QueueItemId);
		if (queueItem == null)
		{
			return;
		}
		try
		{
			if (queueItem.Control != r2.Control || (queueItem.Control == ControlMode.FullAutomation && queueItem.SoftwareControlled && (queueItem.Mode != r2.Mode || queueItem.Accuracy != r2.UserFixedTarget)) || !string.Equals(queueItem.Map.Hash, r2.Hash, StringComparison.OrdinalIgnoreCase) || ModRules.Normalize(QueueItem.ParseMods(queueItem.ModsText)) != ModRules.Normalize(r2.Mods))
			{
				return;
			}
		}
		catch (ArgumentException)
		{
			return;
		}
		queueItem.Completed = r2.Successful;
		queueItem.Outcome = r2.Outcome;
		queueGrid.Items.Refresh();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private static Brush FrozenBrush(byte r, byte g, byte b)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromRgb(r, g, b));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static TextBox Entry(string text)
	{
		return new TextBox
		{
			Text = text,
			Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
			Margin = new Thickness(0.0, 3.0, 0.0, 6.0),
			BorderBrush = new SolidColorBrush(Color.FromRgb(181, 213, 194)),
			Background = new SolidColorBrush(Color.FromRgb(248, 252, 244))
		};
	}

	private static TextBlock Label(string text, double size = 13.0)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
	}

	private static DataGrid Table()
	{
		return new DataGrid
		{
			AutoGenerateColumns = false,
			CanUserAddRows = false,
			CanUserDeleteRows = false,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
			RowHeight = 36.0,
			ColumnHeaderHeight = 30.0,
			Background = new SolidColorBrush(Color.FromRgb(248, 252, 244)),
			BorderThickness = new Thickness(0.0),
			SelectionMode = DataGridSelectionMode.Extended,
			HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(224, 235, 224))
		};
	}

	private Button Button(string text, Func<Task> action, bool primary = false, bool locks = false)
	{
		Func<Task> action2 = action;
		Button button = new Button
		{
			Content = text,
			Padding = new Thickness(11.0, 6.0, 11.0, 6.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
			Background = (primary ? Accent : Brushes.White),
			Foreground = (primary ? Brushes.White : Ink),
			BorderBrush = (primary ? Accent : new SolidColorBrush(Color.FromRgb(181, 213, 194)))
		};
		button.Click += async delegate
		{
			await Guard(action2);
		};
		if (locks)
		{
			editingControls.Add(button);
		}
		return button;
	}

	private static Border Card(UIElement content)
	{
		return new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(224, 248, 252, 244)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(181, 213, 194)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(12.0),
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			Child = content
		};
	}

	private UIElement Layout()
	{
		return CompatibilityLayout();
	}

	private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
	{
		Stop();
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			Write("电源状态改变；输入已停止，返回选歌后重新运行。");
		});
	}

	public void StopForFault()
	{
		Stop();
	}

	private new static UIElement Top(UIElement element)
	{
		DockPanel.SetDock(element, Dock.Top);
		return element;
	}

	private void AddField(Panel panel, string title, TextBox box)
	{
		panel.Children.Add(Label(title, 12.0));
		panel.Children.Add(box);
		editingControls.Add(box);
	}

	private void AddSelection()
	{
		Mods value = QueueItem.ParseMods(mods.Text);
		ExecutionPolicy.Validate(defaultControl, value);
		double accuracy = double.Parse(defaultTarget, CultureInfo.InvariantCulture);
		foreach (Beatmap map in from LibraryEntry e in libraryGrid.SelectedItems
			select e.Map)
		{
			queue.Add(new QueueItem
			{
				Map = map,
				OriginalStars = library.First((LibraryEntry e) => e.Map == map).Metadata.OriginalStars,
				ModsText = ModSelection.Format(value),
				Accuracy = accuracy,
				Mode = defaultMode,
				Control = defaultControl,
				KeysOnlyTargetEnabled = keysOnlyTarget.IsChecked.GetValueOrDefault(),
				KeysOnlyDelayMsReal = validKeysOnlyDelayMs,
				KeysOnlyEarlyMsReal = validKeysOnlyEarlyMs,
				KeysOnlyFallbackMsReal = defaultKeysOnlyFallbackMs,
				KeysOnlyFallbackMaxMsReal = defaultKeysOnlyFallbackMaxMs,
				KeysOnlyJitterDirection = defaultKeysOnlyDirection,
				KeysOnlyJitterShape = defaultKeysOnlyShape,
				KeysOnlyJitterPeakMsReal = defaultKeysOnlyPeakMs,
				KeysOnlyTailLiftMsReal = defaultKeysOnlyTailLiftMs,
				KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs,
				KeysOnlyHoldMsReal = defaultKeysOnlyHoldMs,
				KeysOnlyHoldPeakMsReal = defaultKeysOnlyHoldPeakMs,
				KeysOnlyManualSpinner = defaultKeysOnlyManualSpinner,
				HitKeyUsage = defaultHitKeyUsage,
				CustomHitKeys = customHitKeys,
				HitKeyFirst = hitKeyFirst.Text.Trim(),
				HitKeySecond = hitKeySecond.Text.Trim()
			});
		}
		if (queue.Count > 0)
		{
			queueGrid.SelectedIndex = queue.Count - 1;
		}
		SaveWorkspace();
		Notify("已添加到队列", $"当前 {queue.Count} 项 · 点击队列 Mods 可单独修改。", NoticeKind.Success);
	}

	private void Move(int delta)
	{
		if (queueGrid.SelectedItem is QueueItem queueItem && queue.Contains(queueItem))
		{
			int num = queue.IndexOf(queueItem);
			int num2 = num + delta;
			if (num2 >= 0 && num2 < queue.Count)
			{
				queue.Move(num, num2);
				queueGrid.SelectedItem = queueItem;
			}
		}
	}

	private async Task RunQueue()
	{
		if (scanning)
		{
			throw new InvalidOperationException("谱面库正在刷新，请等待完成。");
		}
		if (execution != null)
		{
			throw new InvalidOperationException("已有队列正在执行。");
		}
		if (!hotkeyReady)
		{
			throw new InvalidOperationException("停止键监测尚未启动，无法开始。");
		}
		if (defaultControl == ControlMode.KeysOnly)
		{
			ReadKeysOnlyDelay();
		}
		queueGrid.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true);
		queueGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
		ValidateConnectedGame(requireState: false);
		SaveSettings();
		SaveWorkspace();
		foreach (QueueItem item in queue)
		{
			item.Mode = defaultMode;
			item.Control = defaultControl;
			item.KeysOnlyTargetEnabled = keysOnlyTarget.IsChecked.GetValueOrDefault();
			item.KeysOnlyDelayMsReal = validKeysOnlyDelayMs;
			item.KeysOnlyEarlyMsReal = validKeysOnlyEarlyMs;
			item.KeysOnlyJitterDirection = defaultKeysOnlyDirection;
			item.KeysOnlyJitterShape = defaultKeysOnlyShape;
			item.KeysOnlyJitterPeakMsReal = defaultKeysOnlyPeakMs;
			item.KeysOnlyTailLiftMsReal = defaultKeysOnlyTailLiftMs;
			item.KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs;
			item.KeysOnlyHoldMsReal = defaultKeysOnlyHoldMs;
			item.KeysOnlyHoldPeakMsReal = defaultKeysOnlyHoldPeakMs;
			item.KeysOnlyManualSpinner = defaultKeysOnlyManualSpinner;
			item.HitKeyUsage = defaultHitKeyUsage;
			item.CustomHitKeys = customHitKeys;
			item.HitKeyFirst = hitKeyFirst.Text.Trim();
			item.HitKeySecond = hitKeySecond.Text.Trim();
		}
		QueueRequest[] array = queue.Select((QueueItem q) => q.Request()).ToArray();
		foreach (QueueRequest queueRequest in array)
		{
			try
			{
				ExecutionPolicy.Validate(queueRequest.Control, queueRequest.Mods);
			}
			catch (ArgumentException ex)
			{
				throw new ArgumentException("队列项 " + System.IO.Path.GetFileNameWithoutExtension(queueRequest.FilePath) + "：" + ex.Message, ex);
			}
			if (!File.Exists(queueRequest.FilePath))
			{
				throw new IOException("队列文件缺失：" + System.IO.Path.GetFileName(queueRequest.FilePath));
			}
			Beatmap beatmap = ClientRules.Read(queueRequest.FilePath, ClientRules.EffectiveMods(queueRequest.Mods, queueRequest.Client), queueRequest.Client);
			if (queueRequest.ExpectedHash != null && beatmap.Hash != queueRequest.ExpectedHash)
			{
				throw new IOException("队列文件已变化，请刷新并重新规划：" + beatmap.Display);
			}
		}
		QueueItem[] source = queue.Where((QueueItem q) => !q.Completed).ToArray();
		IReadOnlyList<QueueRequest> requests = source.Select((QueueItem q) => q.Request()).ToArray();
		activeRows = source;
		runner.Opening = ReadOpeningOptions();
		runner.AccuracyPolicy = (NeedsAccuracyPolicy() ? ReadAccuracyPolicy() : new AccuracyPolicy());
		runner.Calibration = (settings.CalibrationEnabled ? settings.Calibration : null);
		if (requests.Count == 0)
		{
			throw new InvalidOperationException("没有未完成项；全部完成后可点击“重新运行全部”。");
		}
		if (requests.Any(delegate(QueueRequest r)
		{
			bool flag = (r.Control == ControlMode.KeysOnly && r.KeysOnlyTargetEnabled) || (r.Control == ControlMode.FullAutomation && ExecutionPolicy.SoftwareInput(r.Mods));
			if (flag)
			{
				double targetAccuracy = r.TargetAccuracy;
				bool flag2 = ((targetAccuracy < 0.0 || targetAccuracy > 100.0) ? true : false);
				flag = flag2 || !double.IsFinite(r.TargetAccuracy);
			}
			return flag;
		}))
		{
			throw new ArgumentException("准确度必须介于 0 与 100。");
		}
		modSelector.IsEnabled = false;
		execution = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
		foreach (Control editingControl in editingControls)
		{
			editingControl.IsEnabled = false;
		}
		UiMotion.SetEnabled(this, value: false);
		if (runButton != null)
		{
			runButton.Content = "正在准备…";
		}
		overlayItemIndex = 0;
		overlayItemCount = requests.Count;
		SetOverlayStatus("正在准备", "3 秒后开始；F12 随时停止。", OverlayTone.Active);
		try
		{
			await AppLog.RequireReady();
			await StartService();
			Stopwatch connectWatch = Stopwatch.StartNew();
			while (!client.Connected || client.Snapshot.State < 0 || client.Snapshot.Received == 0L || Stopwatch.GetElapsedTime(client.Snapshot.Received).TotalMilliseconds > 1000.0)
			{
				execution.Token.ThrowIfCancellationRequested();
				if (connectWatch.ElapsedMilliseconds > 15000)
				{
					throw new IOException("本机状态服务尚未就绪；未发送游戏输入。");
				}
				await Task.Delay(50, execution.Token);
			}
			ValidateConnectedGame();
			Write("3 秒后开始。F12 随时停止；游戏失去焦点会停止输入。");
			await Task.Delay(3000, execution.Token);
			QueueRunner queueRunner = runner;
			HumanProfile humanProfile = profile;
			string osuExecutable = settings.OsuExecutable;
			string text = AppLog.Current?.DirectoryPath;
			await queueRunner.Run(requests, humanProfile, osuExecutable, (text != null) ? System.IO.Path.Combine(text, "runs") : DataFile("results"), execution.Token);
			Notify("队列已完成", "完成记录及已取得的成绩已保存。", NoticeKind.Success);
			SetOverlayStatus("队列完成", "完成记录及已取得的成绩已保存。", OverlayTone.Success);
		}
		catch (OperationCanceledException)
		{
			Write("执行已停止，软件输入已停止。");
			Notify("执行已停止", "返回选歌后可重新运行未完成项。");
			SetOverlayStatus("已停止", "执行已停止，软件输入已停止。", OverlayTone.Warning);
		}
		finally
		{
			runner.EmergencyRelease();
			execution.Dispose();
			execution = null;
			modSelector.IsEnabled = true;
			foreach (Control editingControl2 in editingControls)
			{
				editingControl2.IsEnabled = true;
			}
			SyncQueuePanel();
			if (runButton != null)
			{
				runButton.Content = "▶ 运行队列";
			}
			RefreshVisualPreferences();
		}
	}

	private async Task StartService()
	{
		(int Port, string Message) service = await Task.Run(() => TosuService.Ensure(settings.Port, settings.OsuExecutable, runner.GameProcessId, settings.PrecisePollRateMs));
		if (service.Port != settings.Port)
		{
			settings = settings with
			{
				Port = service.Port
			};
			port.Text = service.Port.ToString(CultureInfo.InvariantCulture);
			await client.RestartAsync(new Uri($"ws://127.0.0.1:{service.Port}/"));
			WriteJson("settings.json", settings);
		}
		Write(service.Message);
	}

	private Task MonitorKeys()
	{
		return Task.Factory.StartNew(delegate
		{
			HotkeyMonitor.Run(Native.GetAsyncKeyState, Stop, delegate
			{
				base.Dispatcher.BeginInvoke((Func<bool?>)delegate
				{
					bool? result = (pause.IsChecked = !pause.IsChecked.GetValueOrDefault());
					return result;
				});
			}, PollOverlayKey, () => lifetime.IsCancellationRequested, delegate(bool ready)
			{
				hotkeyReady = ready;
			}, delegate(Exception ex)
			{
				Exception ex2 = ex;
				AppLog.Fault(ex2, "hotkey-monitor");
				if (!base.Dispatcher.HasShutdownStarted)
				{
					base.Dispatcher.BeginInvoke((Action)delegate
					{
						ReportFault(new IOException("F12/F9 监测已退出，已停止输入并禁止再次运行；请重启软件。", ex2));
					});
				}
			}, Thread.Sleep);
		}, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
	}

	private void Stop()
	{
		Volatile.Write(ref overlayRun, null);
		try
		{
			execution?.Cancel();
		}
		catch (ObjectDisposedException)
		{
		}
		runner.EmergencyRelease();
		Exception ex2 = runner.TakeReleaseFailure();
		if (ex2 != null)
		{
			Write(ex2.Message);
			Notify("按键释放未确认", "队列已停止，请释放击打键并检查日志。", NoticeKind.Error);
		}
	}

	private async Task Guard(Func<Task> work)
	{
		try
		{
			await work();
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			ReportFault(ex2);
		}
	}

	private void Write(string text)
	{
		string text2 = text;
		AppLog.Info("status", text2);
		if (base.Dispatcher.HasShutdownStarted)
		{
			return;
		}
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			log.AppendText($"{DateTime.Now:HH:mm:ss}  {ResultStore.Redact(text2)}{Environment.NewLine}");
			if (log.Text.Length > 65536)
			{
				TextBox textBox = log;
				string text3 = log.Text;
				int length = text3.Length;
				int num = length - 49152;
				textBox.Text = text3.Substring(num, length - num);
			}
			log.ScrollToEnd();
		});
	}

	private static string DataFile(string name)
	{
		return System.IO.Path.Combine(App.DataDirectory, name);
	}

	private static T? ReadJson<T>(string name)
	{
		return AtomicStore.Read<T>(DataFile(name));
	}

	/// <summary>读输入框里的毫秒数；非法值退回缓存值，保证存档与界面一致。</summary>
	private static double TextOrCached(TextBox box, double cached)
	{
		if (double.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
			&& double.IsFinite(value) && value >= 0.0 && value <= 1000.0)
		{
			return value;
		}
		return cached;
	}

	private static void WriteJson<T>(string name, T value)
	{
		AtomicStore.Write(DataFile(name), value);
	}

	private string ClientFile(string name)
	{
		if (workspaceClient != GameClientKind.Lazer)
		{
			return name;
		}
		return "lazer-" + name;
	}

	private void SaveWorkspaceAfterResult()
	{
		try
		{
			SaveWorkspace();
			workspaceDirty = false;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			workspaceDirty = true;
			AppLog.Fault(ex, "workspace-save");
			Notify("队列状态待保存", "成绩已单独保存；队列状态暂存内存，将自动重试，请勿关闭软件。", NoticeKind.Warning);
		}
	}

	private void SaveWorkspace()
	{
		if (!restoringWorkspace)
		{
			ModSelection modOptions = null;
			try
			{
				modOptions = ModSelection.FromMods(QueueItem.ParseMods(mods.Text));
			}
			catch (ArgumentException)
			{
			}
			WriteJson(ClientFile("workspace.json"), new WorkspaceState(defaultTarget, mods.Text, queue.Select((QueueItem q) => q.StoredRequest()).ToArray(), (libraryGrid.SelectedItem as LibraryEntry)?.Map.FilePath, queueGrid.SelectedIndex)
			{
				Control = defaultControl,
				KeysOnlyTargetEnabled = keysOnlyTarget.IsChecked.GetValueOrDefault(),
				KeysOnlyDelayMsReal = validKeysOnlyDelayMs,
				KeysOnlyEarlyMsReal = validKeysOnlyEarlyMs,
				KeysOnlyJitterDirection = defaultKeysOnlyDirection,
				KeysOnlyJitterShape = defaultKeysOnlyShape,
				KeysOnlyJitterPeakMsReal = defaultKeysOnlyPeakMs,
				KeysOnlyTailLiftMsReal = defaultKeysOnlyTailLiftMs,
				KeysOnlyTailLateMsReal = defaultKeysOnlyTailLateMs,
			KeysOnlyFallbackMsReal = defaultKeysOnlyFallbackMs,
				KeysOnlyFallbackMaxMsReal = defaultKeysOnlyFallbackMaxMs,
				KeysOnlyHoldMsReal = defaultKeysOnlyHoldMs,
				KeysOnlyHoldPeakMsReal = defaultKeysOnlyHoldPeakMs,
				KeysOnlyManualSpinner = defaultKeysOnlyManualSpinner,
				HitKeyUsage = defaultHitKeyUsage,
				CustomHitKeys = customHitKeys,
				HitKeyFirst = hitKeyFirst.Text.Trim(),
				HitKeySecond = hitKeySecond.Text.Trim(),
				Opening = ReadOpeningOptions(),
				DefaultMode = defaultMode,
				AccuracyPolicy = ReadAccuracyPolicy(),
				Filter = filter,
				ModOptions = modOptions,
				QueueModTexts = queue.Select((QueueItem q) => q.ModsText).ToArray()
			});
		}
	}

	private void RestoreWorkspace()
	{
		WorkspaceState saved = ReadJson<WorkspaceState>(ClientFile("workspace.json"));
		if ((object)saved == null)
		{
			return;
		}
		restoringWorkspace = true;
		try
		{
			defaultMode = saved.DefaultMode;
			defaultControl = saved.Control;
			defaultTarget = saved.Target;
			double num = (double.IsFinite(saved.KeysOnlyDelayMsReal) ? Math.Clamp(saved.KeysOnlyDelayMsReal, 0.0, 1000.0) : 10.0);
			if (num != saved.KeysOnlyDelayMsReal)
			{
				Write("保存的按键延迟无效，已恢复为有效范围；队列与其他偏好仍保留。");
			}
			saved = saved with
			{
				KeysOnlyDelayMsReal = num
			};
			keysOnlyDelay.Text = saved.KeysOnlyDelayMsReal.ToString(CultureInfo.InvariantCulture);
			validKeysOnlyDelayMs = saved.KeysOnlyDelayMsReal;
			defaultKeysOnlyDirection = (Enum.IsDefined(saved.KeysOnlyJitterDirection) ? saved.KeysOnlyJitterDirection : KeysOnlyJitterDirection.Late);
			keysOnlyDirectionChoice.SelectedIndex = (int)defaultKeysOnlyDirection;
			defaultKeysOnlyShape = (Enum.IsDefined(saved.KeysOnlyJitterShape) ? saved.KeysOnlyJitterShape : KeysOnlyJitterShape.Uniform);
			keysOnlyShapeChoice.SelectedIndex = (int)defaultKeysOnlyShape;
			double num2;
			if (double.IsFinite(saved.KeysOnlyJitterPeakMsReal))
			{
				double keysOnlyJitterPeakMsReal = saved.KeysOnlyJitterPeakMsReal;
				if (keysOnlyJitterPeakMsReal >= -1000.0 && keysOnlyJitterPeakMsReal <= 1000.0)
				{
					num2 = saved.KeysOnlyJitterPeakMsReal;
					goto IL_01c6;
				}
			}
			num2 = 0.0;
			goto IL_01c6;
			IL_030d:
			double num3;
			defaultKeysOnlyHoldPeakMs = num3;
			keysOnlyHoldPeak.Text = defaultKeysOnlyHoldPeakMs.ToString(CultureInfo.InvariantCulture);
			defaultKeysOnlyManualSpinner = saved.KeysOnlyManualSpinner;
			keysOnlyManualSpinner.IsChecked = defaultKeysOnlyManualSpinner;
			keysOnlyTarget.IsChecked = saved.KeysOnlyTargetEnabled;
			defaultHitKeyUsage = (saved.HitKeyUsage.IsValidUsage() ? saved.HitKeyUsage : HitKeyUsage.Alternate);
			hitKeyUsageChoice.SelectedIndex = (int)defaultHitKeyUsage;
			customHitKeys = saved.CustomHitKeys;
			customHitKeyToggle.IsChecked = customHitKeys;
			hitKeyFirst.Text = saved.HitKeyFirst;
			hitKeySecond.Text = saved.HitKeySecond;
			autoSkipIntro.IsChecked = saved.Opening.AutoSkipIntro;
			humanWander.IsChecked = saved.Opening.HumanWander;
			randomAccuracy.IsChecked = saved.AccuracyPolicy?.Randomize ?? false;
			accuracyMin.Text = (saved.AccuracyPolicy?.Minimum ?? 85.0).ToString(CultureInfo.InvariantCulture);
			accuracyMax.Text = (saved.AccuracyPolicy?.Maximum ?? 95.0).ToString(CultureInfo.InvariantCulture);
			if (saved.Queue.Any((QueueRequest q) => q.Mode != defaultMode))
			{
				Write("旧队列的混合模式已统一为保存的默认模式；估计需要重新规划。");
			}
			target.Text = saved.Target;
			mods.Text = saved.Mods;
			modSelector.LoadText(saved.Mods);
			if ((object)saved.Filter != null)
			{
				RestoreFilter(saved.Filter);
			}
			for (int i = 0; i < saved.Queue.Length; i++)
			{
				QueueRequest request = saved.Queue[i];
				Beatmap beatmap = library.FirstOrDefault((LibraryEntry m) => string.Equals(m.Map.FilePath, request.FilePath, StringComparison.OrdinalIgnoreCase))?.Map;
				string text = ((beatmap != null) ? ((request.ExpectedHash != null && !string.Equals(request.ExpectedHash, beatmap.Hash, StringComparison.OrdinalIgnoreCase)) ? "文件已变化，请重新规划" : null) : (File.Exists(request.FilePath) ? "谱面库尚未扫描，请等待自动识别或刷新" : "文件缺失，请恢复文件后重新规划"));
				if (beatmap == null)
				{
					beatmap = new Beatmap
					{
						Client = request.Client,
						FilePath = request.FilePath,
						Title = System.IO.Path.GetFileNameWithoutExtension(request.FilePath),
						Hash = (request.ExpectedHash ?? "")
					};
				}
				if (text != null && request.ExpectedHash != null)
				{
					beatmap = new Beatmap
					{
						Client = request.Client,
						FilePath = beatmap.FilePath,
						Title = beatmap.Title,
						Artist = beatmap.Artist,
						Difficulty = beatmap.Difficulty,
						Hash = request.ExpectedHash
					};
				}
				ObservableCollection<QueueItem> observableCollection = queue;
				QueueItem obj = new QueueItem
				{
					OriginalStars = request.OriginalStars,
					Id = ((request.Id == Guid.Empty) ? Guid.NewGuid() : request.Id),
					Completed = (request.Completed && request.Control == defaultControl),
					Outcome = ((request.Completed && request.Control == defaultControl) ? "完成" : "等待"),
					Map = beatmap,
					Mode = defaultMode,
					Control = defaultControl,
					KeysOnlyTargetEnabled = saved.KeysOnlyTargetEnabled,
					KeysOnlyDelayMsReal = saved.KeysOnlyDelayMsReal,
					KeysOnlyJitterDirection = saved.KeysOnlyJitterDirection,
					KeysOnlyJitterShape = saved.KeysOnlyJitterShape,
					KeysOnlyJitterPeakMsReal = saved.KeysOnlyJitterPeakMsReal,
					KeysOnlyTailLiftMsReal = saved.KeysOnlyTailLiftMsReal,
			KeysOnlyTailLateMsReal = saved.KeysOnlyTailLateMsReal,
			KeysOnlyEarlyMsReal = saved.KeysOnlyEarlyMsReal,
			KeysOnlyFallbackMsReal = saved.KeysOnlyFallbackMsReal,
			KeysOnlyFallbackMaxMsReal = saved.KeysOnlyFallbackMaxMsReal,
					KeysOnlyHoldMsReal = saved.KeysOnlyHoldMsReal,
					KeysOnlyHoldPeakMsReal = saved.KeysOnlyHoldPeakMsReal,
					KeysOnlyManualSpinner = saved.KeysOnlyManualSpinner,
					HitKeyUsage = defaultHitKeyUsage,
					CustomHitKeys = customHitKeys,
					HitKeyFirst = request.HitKeyFirst,
					HitKeySecond = request.HitKeySecond,
					Accuracy = request.TargetAccuracy
				};
				string[] queueModTexts = saved.QueueModTexts;
				obj.ModsText = ((queueModTexts != null && i < queueModTexts.Length) ? queueModTexts[i] : ModTextOrRaw(request.Mods));
				obj.FileIssue = text;
				obj.Limits = text ?? "";
				observableCollection.Add(obj);
			}
			libraryGrid.SelectedItem = library.FirstOrDefault((LibraryEntry m) => string.Equals(m.Map.FilePath, saved.SelectedMap, StringComparison.OrdinalIgnoreCase));
			queueGrid.SelectedIndex = saved.SelectedQueue;
			SyncQueuePanel();
			goto end_IL_0033;
			IL_0233:
			double num4;
			defaultKeysOnlyTailLiftMs = num4;
			keysOnlyTailLift.Text = defaultKeysOnlyTailLiftMs.ToString(CultureInfo.InvariantCulture);
			defaultKeysOnlyEarlyMs = (double.IsFinite(saved.KeysOnlyEarlyMsReal) ? Math.Clamp(saved.KeysOnlyEarlyMsReal, 0.0, 1000.0) : 0.0);
			keysOnlyEarly.Text = defaultKeysOnlyEarlyMs.ToString(CultureInfo.InvariantCulture);
			validKeysOnlyEarlyMs = defaultKeysOnlyEarlyMs;
			defaultKeysOnlyTailLateMs = (double.IsFinite(saved.KeysOnlyTailLateMsReal) ? Math.Clamp(saved.KeysOnlyTailLateMsReal, 0.0, 1000.0) : 0.0);
			keysOnlyTailLate.Text = defaultKeysOnlyTailLateMs.ToString(CultureInfo.InvariantCulture);
			defaultKeysOnlyFallbackMs = (double.IsFinite(saved.KeysOnlyFallbackMsReal) ? Math.Clamp(saved.KeysOnlyFallbackMsReal, 0.0, 1000.0) : 0.0);
			keysOnlyFallback.Text = defaultKeysOnlyFallbackMs.ToString(CultureInfo.InvariantCulture);
			defaultKeysOnlyFallbackMaxMs = ((double.IsFinite(saved.KeysOnlyFallbackMaxMsReal) && saved.KeysOnlyFallbackMaxMsReal > defaultKeysOnlyFallbackMs)
				? Math.Clamp(saved.KeysOnlyFallbackMaxMsReal, 0.0, 1000.0)
				: defaultKeysOnlyFallbackMs);
			keysOnlyFallbackMax.Text = defaultKeysOnlyFallbackMaxMs.ToString(CultureInfo.InvariantCulture);
			double num5;
			if (double.IsFinite(saved.KeysOnlyHoldMsReal))
			{
				double keysOnlyJitterPeakMsReal = saved.KeysOnlyHoldMsReal;
				if (keysOnlyJitterPeakMsReal >= 20.0 && keysOnlyJitterPeakMsReal <= 1000.0)
				{
					num5 = saved.KeysOnlyHoldMsReal;
					goto IL_02a0;
				}
			}
			num5 = 20.0;
			goto IL_02a0;
			IL_02a0:
			defaultKeysOnlyHoldMs = num5;
			keysOnlyHold.Text = defaultKeysOnlyHoldMs.ToString(CultureInfo.InvariantCulture);
			if (double.IsFinite(saved.KeysOnlyHoldPeakMsReal))
			{
				double keysOnlyJitterPeakMsReal = saved.KeysOnlyHoldPeakMsReal;
				if (keysOnlyJitterPeakMsReal >= -1000.0 && keysOnlyJitterPeakMsReal <= 1000.0)
				{
					num3 = saved.KeysOnlyHoldPeakMsReal;
					goto IL_030d;
				}
			}
			num3 = 20.0;
			goto IL_030d;
			IL_01c6:
			defaultKeysOnlyPeakMs = num2;
			keysOnlyPeak.Text = defaultKeysOnlyPeakMs.ToString(CultureInfo.InvariantCulture);
			if (double.IsFinite(saved.KeysOnlyTailLiftMsReal))
			{
				double keysOnlyJitterPeakMsReal = saved.KeysOnlyTailLiftMsReal;
				if (keysOnlyJitterPeakMsReal >= 0.0 && keysOnlyJitterPeakMsReal <= 1000.0)
				{
					num4 = saved.KeysOnlyTailLiftMsReal;
					goto IL_0233;
				}
			}
			num4 = 0.0;
			goto IL_0233;
			end_IL_0033:;
		}
		finally
		{
			restoringWorkspace = false;
		}
		SaveWorkspace();
	}

	private static string ModTextOrRaw(Mods value)
	{
		try
		{
			return ModSelection.Format(value);
		}
		catch (ArgumentException)
		{
			return value.ToString();
		}
	}

	private static double Number(TextBox box, double min, double max)
	{
		if (!double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !double.IsFinite(result) || result < min || result > max)
		{
			throw new ArgumentException($"无效数值 {box.Text}，允许范围 {min}–{max}。");
		}
		return result;
	}

	private void TrySaveSettings()
	{
		try
		{
			SaveSettings();
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is IOException) ? 1 : 0) != 0)
		{
			AppLog.Info("settings-save", "Settings not persisted", new
			{
				Reason = ex.Message
			});
		}
	}

	private void SaveSettings()
	{
		settings = settings with
		{
			OsuExecutable = osuPath.Text.Trim(),
			Songs = songsPath.Text.Trim(),
			Port = (int)Number(port, 1024.0, 65535.0),
			PrecisePollRateMs = (int)Number(precisePoll, 2.0, 50.0),
			RequireOffline = offlineOnly.IsChecked.GetValueOrDefault(),
			DetailedDiagnostics = diagnosticToggle.IsChecked.GetValueOrDefault()
		};
		runner.RequireOffline = settings.RequireOffline;
		runner.DetailedDiagnostics = settings.DetailedDiagnostics;
		WriteJson("settings.json", settings);
	}

	private void UpdateSessionMode()
	{
		runner.RequireOffline = offlineOnly.IsChecked.GetValueOrDefault();
		preparationSummary.Text = (runner.RequireOffline ? "请先进入单人选歌（仅离线）" : "请先进入单人选歌（允许在线）");
		SetOverlayStatus("待机", runner.RequireOffline ? "等待运行队列（仅离线运行）" : "等待运行队列（允许在线）", OverlayTone.Neutral);
	}

	private void InitializeNotices()
	{
		noticeAt = Stopwatch.GetTimestamp();
		noticeTimer.Tick += delegate
		{
			long timestamp = Stopwatch.GetTimestamp();
			double totalMilliseconds = Stopwatch.GetElapsedTime(noticeAt, timestamp).TotalMilliseconds;
			noticeAt = timestamp;
			if (notices.Advance(Math.Min(totalMilliseconds, 250.0), base.IsActive, noticeHost.IsMouseOver))
			{
				RenderNotices(animate: false);
			}
		};
		noticeTimer.Start();
		base.Closed += delegate
		{
			noticeTimer.Stop();
		};
	}

	private void Notify(string title, string detail = "", NoticeKind kind = NoticeKind.Info)
	{
		string title2 = title;
		string detail2 = detail;
		if (base.Dispatcher.HasShutdownStarted)
		{
			return;
		}
		if (!base.Dispatcher.CheckAccess())
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				Notify(title2, detail2, kind);
			});
			return;
		}
		title2 = ResultStore.Redact(title2);
		detail2 = ResultStore.Redact(detail2);
		if (notices.Add(title2, detail2, kind, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
		{
			RenderNotices(animate: true);
		}
	}

	private void RenderNotices(bool animate)
	{
		noticeHost.Children.Clear();
		foreach (Notice item in notices.Items)
		{
			SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(item.Kind switch
			{
				NoticeKind.Error => "#A33D36", 
				NoticeKind.Warning => "#80591F", 
				NoticeKind.Success => "#24674F", 
				_ => "#315D51", 
			}));
			DockPanel dockPanel = new DockPanel();
			Button button = new Button
			{
				Content = "×",
				ToolTip = "关闭提示",
				MinHeight = 24.0,
				Width = 24.0,
				Height = 24.0,
				Padding = new Thickness(0.0),
				BorderThickness = new Thickness(0.0),
				Background = Brushes.Transparent,
				Foreground = solidColorBrush,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0)
			};
			AutomationProperties.SetName(button, "关闭提示");
			button.Click += delegate
			{
				notices.Dismiss(item.Id);
				RenderNotices(animate: false);
			};
			DockPanel.SetDock(button, Dock.Right);
			dockPanel.Children.Add(button);
			TextBlock textBlock = new TextBlock();
			TextBlock textBlock2 = textBlock;
			textBlock2.Text = item.Kind switch
			{
				NoticeKind.Error => "✕", 
				NoticeKind.Warning => "!", 
				NoticeKind.Success => "✓", 
				_ => "i", 
			};
			textBlock.FontWeight = FontWeights.Bold;
			textBlock.Foreground = Brushes.White;
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			textBlock.FontSize = 12.0;
			TextBlock child = textBlock;
			Border element = new Border
			{
				Child = child,
				Width = 22.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(11.0),
				Background = solidColorBrush,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top
			};
			DockPanel.SetDock(element, Dock.Left);
			dockPanel.Children.Add(element);
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(new TextBlock
			{
				Text = item.Title,
				Foreground = Ink,
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				TextWrapping = TextWrapping.Wrap
			});
			if (!string.IsNullOrEmpty(item.Detail))
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = item.Detail,
					Foreground = new SolidColorBrush(Color.FromRgb(79, 106, 93)),
					FontSize = 12.0,
					TextWrapping = TextWrapping.Wrap,
					Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
				});
			}
			dockPanel.Children.Add(stackPanel);
			Border border = new Border
			{
				Background = new SolidColorBrush(Color.FromArgb(250, 252, 254, 249)),
				Padding = new Thickness(14.0, 12.0, 12.0, 12.0),
				CornerRadius = new CornerRadius(12.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0),
				Child = dockPanel,
				Effect = new DropShadowEffect
				{
					Color = Color.FromRgb(32, 60, 49),
					Opacity = 0.16,
					BlurRadius = 18.0,
					ShadowDepth = 4.0
				},
				RenderTransform = new TranslateTransform()
			};
			AutomationProperties.SetName(border, item.Title + " " + item.Detail);
			AutomationProperties.SetLiveSetting(border, AutomationLiveSetting.Polite);
			noticeHost.Children.Add(border);
			if (animate && UiMotion.GetEnabled(this))
			{
				border.Opacity = 0.75;
				border.BeginAnimation(UIElement.OpacityProperty, UiMotion.To(1.0));
				((TranslateTransform)border.RenderTransform).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-8.0, 0.0, TimeSpan.FromMilliseconds(180.0))
				{
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				});
			}
		}
	}

	public void ReportFault(Exception ex)
	{
		Stop();
		string text = AppLog.Fault(ex, "operation");
		AppLog.Current?.FlushAsync();
		RefreshLogLocation();
		string message = ex.Message;
		string text2 = PointerGuidance.FaultAdvice(message) ?? ((message.Contains("组合输入") || message.Contains("输入法")) ? "已尝试临时关闭游戏组合输入；如仍失败，在当前输入法内切换到英文输入，再运行队列，无需安装英文键盘。" : (message.Contains("不受支持") ? "请在游戏中改为受支持的 16:9 分辨率，再运行队列。" : ((message.Contains("谱面") || message.Contains("文件")) ? "检查谱面文件及队列，刷新后重新规划。" : ((message.Contains("Raw Input") || message.Contains("灵敏度")) ? "在 osu! 中关闭 Raw Input，并将鼠标灵敏度设为 1。" : (message.Contains("权限") ? "确认游戏与软件权限等级一致。" : (message.Contains("选歌") ? "先自行进入单人选歌，再运行未完成队列。" : ((message.Contains("服务") || message.Contains("布局") || message.Contains("状态")) ? "在“路径与服务状态”检查连接，再重新运行。" : "详情已保留在“路径与服务状态”，处理后可重新运行未完成项。")))))));
		Write("错误 [" + text + "]：" + message);
		Notify(message, text2 + " 故障编号：" + text, NoticeKind.Error);
		SetOverlayStatus("需要处理", message, OverlayTone.Warning);
	}

	private OpeningOptions ReadOpeningOptions()
	{
		return new OpeningOptions(autoSkipIntro.IsChecked.GetValueOrDefault(), humanWander.IsChecked.GetValueOrDefault());
	}

	private UIElement OpeningControls()
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(autoSkipIntro);
		stackPanel.Children.Add(humanWander);
		TextBlock element = Label("整队生效 · 游移仅在人手模式启用", 11.0);
		stackPanel.Children.Add(element);
		CheckBox[] array = new CheckBox[2] { autoSkipIntro, humanWander };
		foreach (CheckBox checkBox in array)
		{
			editingControls.Add(checkBox);
			checkBox.Checked += delegate
			{
				Changed();
			};
			checkBox.Unchecked += delegate
			{
				Changed();
			};
		}
		return stackPanel;
		void Changed()
		{
			if (!restoringWorkspace && !syncingPanel && !rendering && execution == null)
			{
				SaveWorkspace();
			}
		}
	}

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint process);

	private bool OverlayGameForeground(out nint window)
	{
		window = Native.GetForegroundWindow();
		if (window != 0)
		{
			int? gameProcessId = runner.GameProcessId;
			if (gameProcessId.HasValue)
			{
				int valueOrDefault = gameProcessId.GetValueOrDefault();
				GetWindowThreadProcessId(window, out var process);
				if (process == (uint)valueOrDefault && Native.IsWindowVisible(window))
				{
					return !Native.IsIconic(window);
				}
				return false;
			}
		}
		return false;
	}

	private void SetOverlayStatus(string headline, string message, OverlayTone tone)
	{
		string headline2 = headline;
		string message2 = message;
		if (base.Dispatcher.HasShutdownStarted)
		{
			return;
		}
		if (!base.Dispatcher.CheckAccess())
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				SetOverlayStatus(headline2, message2, tone);
			});
		}
		else
		{
			overlayStatus = new OverlayStatus(headline2, message2, tone, OverlayFooter());
		}
	}

	private string OverlayFooter()
	{
		object obj = client.Snapshot.Client switch
		{
			GameClientKind.Lazer => "Lazer", 
			GameClientKind.Stable => "Stable", 
			_ => "未连接", 
		};
		string text = ((execution != null && overlayItemCount > 0) ? $"第 {Math.Min(overlayItemIndex + 1, overlayItemCount)}/{overlayItemCount} 首" : ((queue.Count > 0) ? $"队列 {queue.Count} 项" : "未加入队列"));
		return (string?)obj + " · " + text;
	}

	private UIElement OverlaySettings()
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(Label("游戏内悬浮层", 17.0));
		overlayEnabled.IsChecked = settings.Overlay.Enabled;
		overlayPosition.ItemsSource = new string[4] { "左上角", "右上角", "左下角", "右下角" };
		overlayPosition.SelectedIndex = (int)(Enum.IsDefined(settings.Overlay.Corner) ? settings.Overlay.Corner : OverlayCorner.TopLeft);
		WrapPanel wrapPanel = new WrapPanel();
		wrapPanel.Children.Add(overlayEnabled);
		wrapPanel.Children.Add(overlayPosition);
		wrapPanel.Children.Add(Button("显示／隐藏", delegate
		{
			settings = settings with
			{
				Overlay = settings.Overlay with
				{
					Visible = !settings.Overlay.Visible
				}
			};
			if (!rendering)
			{
				WriteJson("settings.json", settings);
			}
			RefreshOverlay();
			return Task.CompletedTask;
		}));
		stackPanel.Children.Add(wrapPanel);
		stackPanel.Children.Add(overlayHint);
		stackPanel.Children.Add(Label("游玩时显示曲名/模式；单人选歌时显示准备进度、故障原因和队列位置。悬浮层不会抢焦点或拦截鼠标；Windows 透明效果不可用时使用实色底板；独占全屏可能遮住悬浮层。", 12.0));
		overlayEnabled.Checked += delegate
		{
			Save();
		};
		overlayEnabled.Unchecked += delegate
		{
			Save();
		};
		overlayPosition.SelectionChanged += delegate
		{
			Save();
		};
		return stackPanel;
		void Save()
		{
			settings = settings with
			{
				Overlay = settings.Overlay with
				{
					Enabled = overlayEnabled.IsChecked.GetValueOrDefault(),
					Corner = (OverlayCorner)Math.Max(0, overlayPosition.SelectedIndex)
				}
			};
			if (!rendering)
			{
				SaveSettings();
				overlayFailed = false;
			}
		}
	}

	private void StartOverlay()
	{
		overlayTimer.Tick += delegate
		{
			RefreshOverlay();
		};
		overlayTimer.Start();
	}

	private void PollOverlayKey()
	{
		if (lifetime.IsCancellationRequested)
		{
			return;
		}
		bool down = (Native.GetAsyncKeyState(46) & 0x8000) != 0;
		GameSnapshot snapshot = client.Snapshot;
		bool conflict = OverlayHotkey.Conflicts(snapshot.K1, snapshot.K2);
		bool flag = OverlayHotkey.Eligible(snapshot, client.Connected, runner.GameProcessId, Stopwatch.GetTimestamp());
		if (!overlayHotkey.Poll(down, OverlayGameForeground(out var _), settings.Overlay.Enabled && flag, conflict))
		{
			return;
		}
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			if (lifetime.IsCancellationRequested || !OverlayGameForeground(out var _) || !settings.Overlay.Enabled || OverlayHotkey.Conflicts(client.Snapshot.K1, client.Snapshot.K2))
			{
				return;
			}
			settings = settings with
			{
				Overlay = settings.Overlay with
				{
					Visible = !settings.Overlay.Visible
				}
			};
			try
			{
				SaveSettings();
				RefreshOverlay();
			}
			catch (Exception ex)
			{
				OverlayFault(ex);
			}
		});
	}

	private void RefreshOverlay()
	{
		if (overlayFailed || rendering || lifetime.IsCancellationRequested)
		{
			return;
		}
		try
		{
			GameSnapshot snapshot = client.Snapshot;
			string text = (OverlayHotkey.Conflicts(snapshot.K1, snapshot.K2) ? "Del 已绑定为击打键，快捷键停用；请使用此处显示／隐藏按钮。" : "仅游玩中按 Del 隐藏／显示；选歌时使用此处按钮。");
			if (overlayHint.Text != text)
			{
				overlayHint.Text = text;
			}
			OverlayRunContext overlayRunContext = Volatile.Read(ref overlayRun);
			if ((object)overlayRunContext != null)
			{
				overlayRunContext = overlayRunContext with
				{
					Phase = runner.OverlayPhase
				};
			}
			OverlayView view = overlayState.Update(snapshot, client.Connected, Stopwatch.GetTimestamp(), overlayRunContext);
			bool flag = snapshot.State == 5;
			int num = snapshot.State;
			bool flag2 = ((num == 2 || num == 7) ? true : false);
			bool flag3 = flag2;
			bool flag4 = (!snapshot.ProcessId.HasValue || snapshot.ProcessId == runner.GameProcessId) && DetectionPolicy.SameDirectory(System.IO.Path.GetDirectoryName(settings.OsuExecutable), snapshot.GameFolder);
			if (!settings.Overlay.Enabled || !settings.Overlay.Visible || !flag4 || snapshot.Mode != 0 || (!flag && !flag3) || !OverlayGameForeground(out var window))
			{
				overlayWindow?.Hide();
				return;
			}
			if (flag)
			{
				ClientArea clientArea = WindowsDisplay.Observe(window).Client;
				if ((object)clientArea == null)
				{
					overlayWindow?.Hide();
					return;
				}
				OverlayView view2 = overlayState.StatusView(snapshot, client.Connected, Stopwatch.GetTimestamp(), overlayStatus with
				{
					Footer = OverlayFooter()
				});
				if (overlayWindow == null)
				{
					overlayWindow = new OverlayWindow();
				}
				overlayWindow.Present(view2, OverlayState.Place(clientArea, settings.Overlay.Corner, 380, 110), OverlayLayout.Status);
				return;
			}
			WindowDisplayObservation windowDisplayObservation = WindowsDisplay.Observe(window);
			ClientArea clientArea2 = windowDisplayObservation.Client;
			if ((object)clientArea2 == null)
			{
				overlayWindow?.Hide();
				return;
			}
			if ((object)snapshot.Display != null && snapshot.Received > 0 && Stopwatch.GetElapsedTime(snapshot.Received).TotalMilliseconds <= 1000.0)
			{
				try
				{
					ViewportGeometry geometry = ((snapshot.Client == GameClientKind.Lazer) ? ClientAdapters.For(snapshot.Client).ReadField(window, snapshot) : Playfield.Read(window, settings.CalibrationEnabled ? settings.Calibration : null, snapshot.Display, windowDisplayObservation)).Geometry;
					clientArea2 = new ClientArea(geometry.X, geometry.Y, geometry.Width, geometry.Height, clientArea2.Dpi);
				}
				catch (Exception ex) when (((ex is IOException || ex is ArgumentException || ex is InvalidOperationException) ? 1 : 0) != 0)
				{
					overlayWindow?.Hide();
					return;
				}
			}
			if (overlayWindow == null)
			{
				overlayWindow = new OverlayWindow();
			}
			overlayWindow.Present(view, OverlayState.Place(clientArea2, settings.Overlay.Corner));
		}
		catch (Exception ex2)
		{
			OverlayFault(ex2);
		}
	}

	private void OverlayFault(Exception ex)
	{
		if (!overlayFailed)
		{
			overlayFailed = true;
			try
			{
				overlayWindow?.Hide();
			}
			catch (InvalidOperationException)
			{
			}
			string text = AppLog.Fault(ex, "overlay-display");
			Write("悬浮层已停用，不影响播放。故障编号：" + text);
			Notify("悬浮层显示失败", "播放控制不受影响；可在路径与服务状态重新启用。故障编号：" + text, NoticeKind.Warning);
		}
	}

	private void CloseOverlay()
	{
		overlayTimer.Stop();
		try
		{
			overlayWindow?.Close();
		}
		catch (Exception error)
		{
			AppLog.Fault(error, "overlay-close");
		}
		overlayWindow = null;
	}

	private UIElement ModeControls()
	{
		StackPanel stackPanel = new StackPanel();
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 5.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(66.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		TextBlock textBlock = Label("操作方式", 12.0);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0);
		grid.Children.Add(textBlock);
		controlChoice.Items.Add("完整自动");
		controlChoice.Items.Add("仅移动光标 · 手动按键");
		controlChoice.Items.Add("仅按键 · 手动移动");
		controlChoice.SelectedIndex = 0;
		AutomationProperties.SetName(controlChoice, "整队操作方式");
		Grid.SetColumn(controlChoice, 1);
		grid.Children.Add(controlChoice);
		stackPanel.Children.Add(grid);
		controlChoice.SelectionChanged += delegate
		{
			ChangeControl();
		};
		editingControls.Add(controlChoice);
		StackPanel stackPanel2 = new StackPanel
		{
			Children = { (UIElement)mechanical }
		};
		modeHint.FontSize = 11.0;
		modeHint.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		modeHint.Visibility = Visibility.Collapsed;
		stackPanel2.Children.Add(modeHint);
		mechanicalSurface.Children.Add(stackPanel2);
		stackPanel.Children.Add(new Border
		{
			Background = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 241, 235)),
			BorderBrush = new SolidColorBrush(Color.FromRgb(216, 143, 130)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 7.0, 9.0, 7.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
			Child = mechanicalSurface
		});
		mechanical.Checked += delegate
		{
			ChangeMode();
		};
		mechanical.Unchecked += delegate
		{
			ChangeMode();
		};
		editingControls.Add(mechanical);
		return stackPanel;
	}

	private QueueItem[] SelectedRows()
	{
		return queueGrid.SelectedItems.Cast<QueueItem>().ToArray();
	}

	private void SyncQueuePanel()
	{
		if (syncingPanel)
		{
			return;
		}
		syncingPanel = true;
		try
		{
			QueueItem[] array = SelectedRows();
			editScope.Text = ((array.Length == 0) ? "Mods：新增默认值" : ((array.Length == 1) ? ("正在编辑：" + array[0].Title) : $"正在编辑：{array.Length} 项"));
			ModSelector obj = modSelector;
			IEnumerable<string> texts;
			if (array.Length != 0)
			{
				texts = array.Select((QueueItem r) => r.ModsText);
			}
			else
			{
				IEnumerable<string> enumerable = new global::_003C_003Ez__ReadOnlySingleElementList<string>(mods.Text);
				texts = enumerable;
			}
			obj.LoadMany(texts);
			controlChoice.SelectedIndex = (int)(Enum.IsDefined(defaultControl) ? defaultControl : ((ControlMode)(-1)));
			mechanical.IsChecked = defaultMode == AimMode.Mechanical;
			bool flag = defaultControl == ControlMode.AimOnly;
			bool flag2 = defaultControl == ControlMode.KeysOnly;
			bool flag3 = defaultControl != ControlMode.FullAutomation;
			controlChoice.IsEnabled = execution == null;
			bool flag4 = flag2 && keysOnlyTarget.IsChecked.GetValueOrDefault();
			bool flag5 = flag2 || defaultControl == ControlMode.FullAutomation;
			keysOnlyDelay.IsEnabled = execution == null && flag2;
			keysOnlyDelayTab.IsEnabled = flag5;
			keysOnlyDirectionChoice.IsEnabled = execution == null && flag2;
			keysOnlyShapeChoice.IsEnabled = execution == null && flag2;
			keysOnlyPeak.IsEnabled = execution == null && flag2;
			keysOnlyTailLift.IsEnabled = execution == null && flag2;
			keysOnlyHold.IsEnabled = execution == null && flag2;
			keysOnlyManualSpinner.IsEnabled = execution == null && flag2;
			hitKeyUsageChoice.IsEnabled = execution == null && flag5;
			customHitKeyToggle.IsEnabled = execution == null && flag5;
			hitKeyFirst.IsEnabled = customHitKeys && flag5;
			hitKeySecond.IsEnabled = customHitKeys && flag5;
			SyncHitKeyPanel();
			keysOnlyTarget.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
			keysOnlyTarget.IsEnabled = execution == null;
			fixedAccuracyLabel.Visibility = (flag2 ? Visibility.Collapsed : Visibility.Visible);
			fixedAccuracyColumn.Width = new GridLength(flag2 ? 124 : 86);
			bool flag6 = ((array.Length == 0) ? (!IsSoftwareText(mods.Text)) : array.All((QueueItem r) => !r.SoftwareControlled));
			bool flag7 = !flag3 && defaultMode == AimMode.Mechanical;
			humanWander.IsEnabled = execution == null && !flag2 && !flag7 && !flag6;
			mechanical.IsEnabled = execution == null && !flag6 && !flag3;
			target.Text = (((flag3 && !flag4) || flag6) ? "不适用" : (flag7 ? "100" : ((array.Length == 0) ? defaultTarget : ((array.Select((QueueItem r) => r.Accuracy).Distinct().Count() == 1) ? array[0].Accuracy.ToString(CultureInfo.InvariantCulture) : ""))));
			bool flag8 = execution == null && (!flag3 || flag4) && !flag7 && !flag6;
			target.IsEnabled = flag8 && !randomAccuracy.IsChecked.GetValueOrDefault();
			randomAccuracy.IsEnabled = flag8;
			TextBox textBox = accuracyMin;
			bool isEnabled = (accuracyMax.IsEnabled = flag8 && randomAccuracy.IsChecked.GetValueOrDefault());
			textBox.IsEnabled = isEnabled;
			modeHint.Visibility = ((!(flag3 || flag7 || flag6) || compactLayout) ? Visibility.Collapsed : Visibility.Visible);
			modeHint.Text = (flag2 ? "你来移动 · 软件按键 · 无需手动混按" : (flag ? "软件移动 · 你来按键" : (flag6 ? "练习／观看由游戏及用户操作 · 人手／机械设置保留" : (flag7 ? "固定追求全 300 · 实际最低验收 98%" : "人手模式 · 按设定准确度规划"))));
			target.ToolTip = ((!flag2) ? (flag ? "仅瞄准不使用目标准确度；实际成绩取决于你的击打和软件轨迹" : (flag6 ? "原生 AP/RX/AT/CM 不使用软件目标准确度" : (flag7 ? "机械模式固定追求 100%" : "固定准确度 %，0–100"))) : (flag4 ? "动态软目标，不能保证锁定准确度；100% 尽力争取全 300" : "开启上方目标准确度后可设置；默认尽力命中"));
			if (flag2)
			{
				estimate.Text = (flag4 ? "仅按键 · 动态目标准确度 · 实际取决于你的移动" : "你来移动 · 软件按键 · 尽力命中");
			}
			else if (flag)
			{
				estimate.Text = "软件移动 · 你来按键 · 目标与估计不适用";
			}
			else if (flag6)
			{
				estimate.Text = ((array.Length == 1) ? ExecutionPolicy.Description(QueueItem.ParseMods(array[0].ModsText)) : "练习／观看 · 目标准确度与规划估计不适用");
			}
		}
		finally
		{
			syncingPanel = false;
		}
	}

	private void ChangeKeysOnlyTarget()
	{
		if (syncingPanel || restoringWorkspace || execution != null)
		{
			return;
		}
		bool valueOrDefault = keysOnlyTarget.IsChecked.GetValueOrDefault();
		foreach (QueueItem item in queue)
		{
			item.KeysOnlyTargetEnabled = valueOrDefault;
			if (item.Control == ControlMode.KeysOnly)
			{
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
				item.Limits = "";
			}
		}
		queueGrid.Items.Refresh();
		SyncQueuePanel();
		if (!rendering)
		{
			SaveWorkspace();
		}
	}

	private void ChangeMode()
	{
		if (syncingPanel || execution != null || defaultControl != 0 || !mechanical.IsChecked.HasValue)
		{
			return;
		}
		AimMode aimMode = (defaultMode = (mechanical.IsChecked.GetValueOrDefault() ? AimMode.Mechanical : AimMode.Human));
		foreach (QueueItem item in queue)
		{
			item.Mode = aimMode;
			if (item.SoftwareControlled)
			{
				item.Estimate = "待规划";
				item.Limits = "";
				item.Completed = false;
				item.Outcome = "等待";
				item.RunTarget = null;
			}
		}
		queueGrid.Items.Refresh();
		SyncQueuePanel();
		if (!rendering)
		{
			SaveWorkspace();
		}
		MechanicalRipple();
		Notify((aimMode == AimMode.Mechanical) ? "机械模式已开启" : "已切回人手模式", (aimMode == AimMode.Mechanical) ? "普通 Mods 项追求全 300，最低验收 98%；练习／观看不受影响。" : "普通 Mods 项使用共享人手风格；练习／观看不受影响。");
	}

	private void ChangeControl()
	{
		if (syncingPanel || execution != null)
		{
			return;
		}
		int selectedIndex = controlChoice.SelectedIndex;
		if ((selectedIndex < 0 || selectedIndex > 2) ? true : false)
		{
			return;
		}
		ControlMode next = (ControlMode)controlChoice.SelectedIndex;
		try
		{
			if (next != 0)
			{
				string[] array = (from error in queue.Select(delegate(QueueItem r)
					{
						try
						{
							ExecutionPolicy.Validate(next, QueueItem.ParseMods(r.ModsText));
							return (string)null;
						}
						catch (ArgumentException ex2)
						{
							return r.Title + "：" + ex2.Message;
						}
					})
					where error != null
					select error).ToArray();
				if (array.Length != 0)
				{
					throw new ArgumentException("操作方式或 Mods 冲突：" + string.Join("；", array));
				}
				if (queue.Count == 0)
				{
					ExecutionPolicy.Validate(next, QueueItem.ParseMods(mods.Text));
				}
			}
			defaultControl = next;
			foreach (QueueItem item in queue)
			{
				item.Control = next;
				item.KeysOnlyTargetEnabled = keysOnlyTarget.IsChecked.GetValueOrDefault();
				item.KeysOnlyDelayMsReal = validKeysOnlyDelayMs;
			item.KeysOnlyEarlyMsReal = validKeysOnlyEarlyMs;
				item.RunTarget = null;
				item.Estimate = "待规划";
				item.Limits = "";
				item.Completed = false;
				item.Outcome = "等待";
			}
			queueGrid.Items.Refresh();
			SyncQueuePanel();
			if (!rendering)
			{
				SaveWorkspace();
			}
			if (next == ControlMode.FullAutomation)
			{
				estimate.Text = ((defaultMode == AimMode.Mechanical) ? "机械模式 · 固定追求全 300" : "共享人手风格 · 按谱面难度自适应");
			}
			Notify((next == ControlMode.KeysOnly) ? "你来移动 · 软件按键" : ((next == ControlMode.AimOnly) ? "软件移动 · 你来按键" : "已恢复完整自动操作"), (next == ControlMode.KeysOnly) ? "到物件时间且瞄准后自动击打；无需手动混按击打键。" : ((next == ControlMode.AimOnly) ? "共享人手轨迹；请自行击打、按住滑条和转盘。" : "机械与准确度偏好已恢复。"));
		}
		catch (ArgumentException ex)
		{
			ReportFault(ex);
			SyncQueuePanel();
		}
	}

	private void MechanicalRipple()
	{
		if (UiMotion.GetEnabled(this))
		{
			Ellipse wave = new Ellipse
			{
				Width = 48.0,
				Height = 48.0,
				Fill = new SolidColorBrush(Color.FromRgb(200, 67, 59)),
				Opacity = 0.22,
				IsHitTestVisible = false,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, -1.0, 0.0),
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = new ScaleTransform(0.3, 0.3)
			};
			mechanicalSurface.Children.Add(wave);
			DoubleAnimation animation = new DoubleAnimation(0.3, 7.0, TimeSpan.FromMilliseconds(620.0))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			((ScaleTransform)wave.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			((ScaleTransform)wave.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			DoubleAnimation doubleAnimation = new DoubleAnimation(0.22, 0.0, TimeSpan.FromMilliseconds(620.0));
			doubleAnimation.Completed += delegate
			{
				mechanicalSurface.Children.Remove(wave);
			};
			wave.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
	}

	private void UpdateTarget()
	{
		if (syncingPanel || execution != null || !target.IsEnabled)
		{
			return;
		}
		double result;
		bool flag = !double.TryParse(target.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out result) || !double.IsFinite(result);
		if (!flag)
		{
			bool flag2 = ((result < 0.0 || result > 100.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return;
		}
		QueueItem[] array = SelectedRows();
		if (array.Length == 0)
		{
			defaultTarget = target.Text;
		}
		else
		{
			foreach (QueueItem item in array.Where((QueueItem r) => ((r.Control == ControlMode.KeysOnly && r.KeysOnlyTargetEnabled) || (r.Control == ControlMode.FullAutomation && r.Mode == AimMode.Human)) && r.SoftwareControlled))
			{
				item.Accuracy = result;
				item.RunTarget = null;
				item.Estimate = "待规划";
				item.Completed = false;
				item.Outcome = "等待";
			}
		}
		queueGrid.Items.Refresh();
		if (!rendering && !restoringWorkspace)
		{
			SaveWorkspace();
		}
	}

	private void PatchSelectedMods(Func<Mods, Mods> patch)
	{
		Func<Mods, Mods> patch2 = patch;
		if (syncingPanel || execution != null)
		{
			return;
		}
		QueueItem[] array = SelectedRows();
		try
		{
			if (array.Length == 0)
			{
				Mods arg;
				try
				{
					arg = QueueItem.ParseMods(mods.Text);
				}
				catch (ArgumentException)
				{
					if (patch2(Mods.None) != 0 || patch2(Mods.HD) != 0)
					{
						throw;
					}
					arg = Mods.None;
				}
				Mods value = ModRules.Normalize(patch2(arg));
				ExecutionPolicy.Validate(defaultControl, value);
				mods.Text = ModSelection.Format(value);
			}
			else
			{
				string[] array2 = array.Select(delegate(QueueItem r)
				{
					Mods value2 = Apply(r.ModsText);
					try
					{
						ExecutionPolicy.Validate(defaultControl, value2);
					}
					catch (ArgumentException ex4)
					{
						throw new ArgumentException(r.Title + "：" + ex4.Message, ex4);
					}
					return ModSelection.Format(value2);
				}).ToArray();
				for (int i = 0; i < array.Length; i++)
				{
					array[i].ModsText = array2[i];
					array[i].RunTarget = null;
					array[i].Estimate = (array[i].SoftwareControlled ? "待规划" : "不适用");
					array[i].Limits = "";
					array[i].Completed = false;
					array[i].Outcome = "等待";
				}
			}
			queueGrid.Items.Refresh();
			SyncQueuePanel();
			if (!rendering)
			{
				SaveWorkspace();
			}
		}
		catch (ArgumentException ex2)
		{
			ReportFault(ex2);
			SyncQueuePanel();
		}
		Mods Apply(string text)
		{
			try
			{
				return ModRules.Normalize(patch2(QueueItem.ParseMods(text)));
			}
			catch (ArgumentException)
			{
				if (patch2(Mods.None) != 0 || patch2(Mods.HD) != 0)
				{
					throw;
				}
				return Mods.None;
			}
		}
	}

	private static bool IsSoftwareText(string text)
	{
		try
		{
			return ExecutionPolicy.SoftwareInput(QueueItem.ParseMods(text));
		}
		catch (ArgumentException)
		{
			return true;
		}
	}

	private bool NeedsAccuracyPolicy()
	{
		if ((defaultControl == ControlMode.KeysOnly && keysOnlyTarget.IsChecked.GetValueOrDefault()) || (defaultControl == ControlMode.FullAutomation && defaultMode == AimMode.Human))
		{
			if (queue.Count != 0)
			{
				return queue.Any((QueueItem q) => !q.Completed && q.SoftwareControlled);
			}
			return IsSoftwareText(mods.Text);
		}
		return false;
	}

	private void OpenAuthorPage()
	{
		try
		{
			using (Process.Start(new ProcessStartInfo("https://github.com/OopsDanger")
			{
				UseShellExecute = true
			}))
			{
			}
		}
		catch (Exception ex) when (!(ex is OutOfMemoryException))
		{
			Notify("未能打开作者主页", ex.Message + " 可手动访问 https://github.com/OopsDanger", NoticeKind.Warning);
		}
	}

	private Task RefreshReleaseTrustAsync()
	{
		// 已取消发布签名与完整性校验：不再对自身 exe 做哈希，只刷新作者与版本显示。
		ApplyReleaseState(new ReleaseState(ReleaseTrust.Official, "", null, null, "危险人物"), notify: false);
		return Task.CompletedTask;
	}

	private void ApplyReleaseState(ReleaseState state, bool notify)
	{
		if (!base.Dispatcher.HasShutdownStarted)
		{
			bool isDevelopmentBuild = ReleaseIdentity.IsDevelopmentBuild;
			bool flag = true;
			bool flag3 = false;
			headerMark.Text = ReleaseBranding.HeaderText(state);
			headerMark.Foreground = (flag3 ? WarningInk : ((isDevelopmentBuild || flag) ? OfficialInk : MutedInk));
			headerMark.ToolTip = (flag3 ? ("作者：危险人物 · 此副本未通过完整性校验：" + state.Detail + " 校验信息已写入日志。") : (isDevelopmentBuild ? ("作者：危险人物 · 开发版（" + (ReleaseIdentity.InformationalVersion ?? "dev") + "）") : (flag ? ("作者：" + (state.Author ?? "危险人物") + " · 正式版 " + AppVersion.Display) : "作者：危险人物 · 此副本未附带官方签名。"))) + "\n点击打开作者主页 https://github.com/OopsDanger";
			AppLog.Info("release-integrity", state.Trust.ToString(), new
			{
				Version = AppVersion.Display,
				Build = state.Build,
				Sha256Prefix = state.Sha256Prefix
			});
			if (notify && state.Trust == ReleaseTrust.Altered)
			{
				Notify("程序文件与官方签名不符", state.Detail + " 请从作者处重新获取官方发行版。", NoticeKind.Warning);
			}
		}
	}

	private void ApplyCompactLayout(double height)
	{
		if (compactLayout != height < 650.0 || mechanicalSurface.ToolTip == null)
		{
			compactLayout = height < 650.0;
			modSelector.SetCompact(compactLayout);
			playbackHeading.Visibility = (compactLayout ? Visibility.Collapsed : Visibility.Visible);
			estimate.Visibility = (compactLayout ? Visibility.Collapsed : Visibility.Visible);
			SyncQueuePanel();
			mechanicalSurface.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text")
			{
				Source = estimate
			});
		}
	}

	internal void QuietVisuals()
	{
		Ellipse[] array = mechanicalSurface.Children.OfType<Ellipse>().ToArray();
		foreach (Ellipse ellipse in array)
		{
			ellipse.BeginAnimation(UIElement.OpacityProperty, null);
			mechanicalSurface.Children.Remove(ellipse);
		}
		greeting.BeginAnimation(UIElement.OpacityProperty, null);
		greeting.Opacity = 1.0;
		welcomeLine.BeginAnimation(UIElement.OpacityProperty, null);
		welcomeLine.Opacity = 1.0;
		foreach (Border item in noticeHost.Children.OfType<Border>())
		{
			item.BeginAnimation(UIElement.OpacityProperty, null);
			item.Opacity = 1.0;
			if (item.RenderTransform is TranslateTransform translateTransform)
			{
				translateTransform.BeginAnimation(TranslateTransform.YProperty, null);
				translateTransform.Y = 0.0;
			}
		}
		if (settingsTabs.SelectedContent is UIElement uIElement)
		{
			uIElement.BeginAnimation(UIElement.OpacityProperty, null);
			uIElement.Opacity = 1.0;
		}
	}

	private void RefreshWelcome()
	{
		lastGreeting = WelcomeCopy.Next(welcomeRandom, WelcomeCopy.Greetings.Length, lastGreeting);
		lastLine = WelcomeCopy.Next(welcomeRandom, WelcomeCopy.Lines.Length, lastLine);
		greeting.Text = string.Format(CultureInfo.CurrentCulture, WelcomeCopy.Greetings[lastGreeting], WelcomeCopy.Name(WelcomeCopy.DisplayNameOverride ?? Environment.UserName));
		welcomeLine.Text = WelcomeCopy.Lines[lastLine];
		if (UiMotion.GetEnabled(this) && !nativeMoveSize)
		{
			greeting.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.65, 1.0, TimeSpan.FromMilliseconds(220.0)));
			welcomeLine.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.65, 1.0, TimeSpan.FromMilliseconds(260.0)));
		}
	}

	private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
	{
		UserPreferenceCategory category = e.Category;
		bool flag = (((uint)(category - 1) <= 1u || category == UserPreferenceCategory.General || category == UserPreferenceCategory.VisualStyle) ? true : false);
		if (flag && !base.Dispatcher.HasShutdownStarted)
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				backdropReady = false;
				RefreshVisualPreferences();
			});
		}
	}

	private void OnVisualPreferenceChanged(object? sender, PropertyChangedEventArgs e)
	{
		string propertyName = e.PropertyName;
		bool flag = ((propertyName == "HighContrast" || propertyName == "IsRemoteSession") ? true : false);
		if (flag && !base.Dispatcher.HasShutdownStarted)
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				backdropReady = false;
				RefreshVisualPreferences();
			});
		}
	}

	private void RefreshVisualPreferences()
	{
		UiMotion.SetEnabled(this, !nativeMoveSize && UiMotion.Allows(settings.UiAnimations, rendering, execution != null, SystemParameters.HighContrast));
		if (!backdropReady)
		{
			backdropSource = GlassBackdrop.Apply(this, rendering);
			backdropReady = rendering || new WindowInteropHelper(this).Handle != 0;
			if (workspaceSurface != null)
			{
				workspaceSurface.Background = new SolidColorBrush(backdropSource.StartsWith("Opaque fallback", StringComparison.Ordinal) ? Color.FromRgb(214, 239, 226) : Color.FromArgb(150, 214, 239, 226));
			}
		}
	}

	private void AnimateTabs(TabControl tabs)
	{
		TabControl tabs2 = tabs;
		tabs2.SelectionChanged += delegate(object _, SelectionChangedEventArgs e)
		{
			if (e.Source == tabs2 && UiMotion.GetEnabled(this) && tabs2.SelectedContent is UIElement uIElement)
			{
				uIElement.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.7, 1.0, TimeSpan.FromMilliseconds(180.0)));
			}
		};
	}
}
