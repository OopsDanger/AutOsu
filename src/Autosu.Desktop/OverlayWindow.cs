using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Autosu.Desktop;

internal sealed class OverlayWindow : Window
{
	internal const int ExtendedStyle = 134217888;

	private static readonly Color GameplayInk = Color.FromRgb(92, 37, 63);

	private static readonly Color GameplayMuted = Color.FromRgb(125, 53, 84);

	private static readonly Color GameplaySurface = Color.FromRgb(byte.MaxValue, 228, 239);

	private static readonly Color StatusInk = Color.FromRgb(24, 63, 50);

	private static readonly Color StatusMuted = Color.FromRgb(69, 101, 84);

	private static readonly Color StatusFoot = Color.FromRgb(79, 106, 93);

	private static readonly Color StatusSurface = Color.FromRgb(233, 246, 238);

	private static readonly Color StatusLine = Color.FromRgb(181, 213, 194);

	private static readonly Color StatusAccent = Color.FromRgb(33, 118, 80);

	private static readonly Color StatusWarning = Color.FromRgb(163, 61, 54);

	private static readonly Color StatusSuccess = Color.FromRgb(36, 103, 79);

	private readonly TextBlock title = Text(13.0);

	private readonly TextBlock mode = Text(12.0);

	private readonly TextBlock footer = Text(11.0);

	private readonly StackPanel lines;

	private readonly Border surface;

	private OverlayLayout layout;

	private bool laidOut;

	private OverlayView? last;

	private OverlayBounds? placed;

	private nint handle;

	internal string BackdropSource { get; private set; } = "Not initialized";


	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
	private static extern nint GetWindowLongPtr(nint h, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
	private static extern nint SetWindowLongPtr(nint h, int index, nint value);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int height, uint flags);

	[DllImport("gdi32.dll")]
	private static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight);

	[DllImport("user32.dll")]
	private static extern int SetWindowRgn(nint window, nint region, bool redraw);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint value);

	private static TextBlock Text(double size)
	{
		return new TextBlock
		{
			FontSize = size,
			Foreground = new SolidColorBrush(GameplayInk),
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap
		};
	}

	public OverlayWindow()
	{
		base.ShowActivated = false;
		base.ShowInTaskbar = false;
		base.WindowStyle = WindowStyle.None;
		base.ResizeMode = ResizeMode.NoResize;
		base.AllowsTransparency = false;
		base.Background = Brushes.Transparent;
		base.Topmost = true;
		WindowChrome.SetWindowChrome(this, new WindowChrome
		{
			CaptionHeight = 0.0,
			ResizeBorderThickness = new Thickness(0.0),
			GlassFrameThickness = new Thickness(-1.0),
			CornerRadius = new CornerRadius(0.0),
			UseAeroCaptionButtons = false
		});
		base.Width = 324.0;
		base.Height = 76.0;
		base.Focusable = false;
		base.IsHitTestVisible = false;
		base.FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI");
		base.UseLayoutRounding = true;
		lines = new StackPanel
		{
			Margin = new Thickness(15.0, 13.0, 15.0, 12.0)
		};
		title.FontWeight = FontWeights.SemiBold;
		title.Margin = new Thickness(0.0, 0.0, 0.0, 8.0);
		mode.Foreground = new SolidColorBrush(GameplayMuted);
		footer.FontSize = 11.0;
		footer.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		footer.Visibility = Visibility.Collapsed;
		lines.Children.Add(title);
		lines.Children.Add(mode);
		lines.Children.Add(footer);
		surface = new Border
		{
			Width = 324.0,
			Height = 76.0,
			CornerRadius = new CornerRadius(12.0),
			Background = new SolidColorBrush(GameplaySurface),
			Child = lines
		};
		base.Content = new Viewbox
		{
			Stretch = Stretch.Uniform,
			Child = surface
		};
		base.SourceInitialized += delegate
		{
			handle = new WindowInteropHelper(this).Handle;
			Marshal.SetLastPInvokeError(0);
			nint windowLongPtr = GetWindowLongPtr(handle, -20);
			SetWindowLongPtr(handle, -20, windowLongPtr | 0x80000A0);
			int lastPInvokeError = Marshal.GetLastPInvokeError();
			if (lastPInvokeError != 0)
			{
				throw new Win32Exception(lastPInvokeError, "悬浮层无法启用鼠标穿透。");
			}
			HwndSource.FromHwnd(handle)?.AddHook(Hook);
			laidOut = false;
			ApplyLayout(layout);
		};
	}

	private void ApplyLayout(OverlayLayout next)
	{
		if (!laidOut || layout != next)
		{
			layout = next;
			laidOut = true;
			bool flag = next == OverlayLayout.Status;
			if (handle != 0)
			{
				BackdropSource = GlassBackdrop.Apply(this, rendering: false, flag ? 3102668521u : 3102727935u, overlay: true);
			}
			base.Width = (flag ? 380 : 324);
			base.Height = (flag ? 110 : 76);
			surface.Width = (flag ? 380 : 324);
			surface.Height = (flag ? 110 : 76);
			surface.CornerRadius = new CornerRadius(flag ? 14 : 12);
			surface.BorderThickness = new Thickness(1.0);
			surface.BorderBrush = new SolidColorBrush(Color.FromArgb(195, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			surface.Clip = new RectangleGeometry(new Rect(0.0, 0.0, surface.Width, surface.Height), flag ? 14 : 12, flag ? 14 : 12);
			lines.Margin = (flag ? new Thickness(16.0, 14.0, 16.0, 12.0) : new Thickness(15.0, 13.0, 15.0, 12.0));
			title.FontSize = 13.0;
			title.Margin = (flag ? new Thickness(0.0, 0.0, 0.0, 5.0) : new Thickness(0.0, 0.0, 0.0, 8.0));
			mode.FontSize = 12.0;
			mode.TextWrapping = ((!flag) ? TextWrapping.NoWrap : TextWrapping.Wrap);
			mode.TextTrimming = ((!flag) ? TextTrimming.CharacterEllipsis : TextTrimming.None);
			mode.MaxHeight = (flag ? 40.0 : double.PositiveInfinity);
			footer.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			footer.FontSize = 11.0;
			footer.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
			bool flag2 = BackdropSource.StartsWith("Opaque fallback", StringComparison.Ordinal);
			surface.Background = new SolidColorBrush((!flag) ? (flag2 ? GameplaySurface : Color.FromArgb(22, byte.MaxValue, 228, 239)) : (flag2 ? StatusSurface : Color.FromArgb(22, 233, 246, 238)));
			title.Foreground = new SolidColorBrush(flag ? StatusInk : GameplayInk);
			mode.Foreground = new SolidColorBrush(flag ? StatusMuted : GameplayMuted);
			footer.Foreground = new SolidColorBrush(StatusFoot);
		}
	}

	internal static nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		switch (msg)
		{
		case 33:
			handled = true;
			return 3;
		case 132:
			handled = true;
			return -1;
		default:
			return 0;
		}
	}

	internal static nint Styles(nint window)
	{
		return GetWindowLongPtr(window, -20);
	}

	public void Present(OverlayView view, OverlayBounds bounds, OverlayLayout requested = OverlayLayout.Gameplay)
	{
		ApplyLayout(requested);
		if (last != view)
		{
			title.Text = view.Title;
			mode.Text = view.Mode;
			footer.Text = view.Footer ?? "";
			last = view;
		}
		if (handle == 0)
		{
			new WindowInteropHelper(this).EnsureHandle();
		}
		bool flag = !base.IsVisible;
		if (flag)
		{
			Show();
		}
		if (requested == OverlayLayout.Status)
		{
			TextBlock textBlock = title;
			textBlock.Foreground = new SolidColorBrush(view.Tone switch
			{
				OverlayTone.Active => StatusAccent, 
				OverlayTone.Warning => StatusWarning, 
				OverlayTone.Success => StatusSuccess, 
				_ => StatusInk, 
			});
		}
		else
		{
			title.Foreground = new SolidColorBrush(GameplayInk);
		}
		if (placed != bounds || flag)
		{
			if (!SetWindowPos(handle, -1, bounds.X, bounds.Y, bounds.Width, bounds.Height, 528u))
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "悬浮层定位失败。");
			}
			double num = ((requested == OverlayLayout.Status) ? 380 : 324);
			int num2 = (int)Math.Round((double)(((requested == OverlayLayout.Status) ? 28 : 24) * bounds.Width) / num);
			nint num3 = CreateRoundRectRgn(0, 0, bounds.Width, bounds.Height, num2, num2);
			if (num3 == 0)
			{
				throw new Win32Exception(Marshal.GetLastWin32Error(), "悬浮层边界创建失败。");
			}
			if (SetWindowRgn(handle, num3, redraw: true) == 0)
			{
				DeleteObject(num3);
				throw new Win32Exception(Marshal.GetLastWin32Error(), "悬浮层边界应用失败。");
			}
			placed = bounds;
		}
	}
}
