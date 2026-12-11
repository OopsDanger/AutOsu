using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Autosu.Desktop;

internal static class SwitchMotion
{
	public static readonly DependencyProperty ActiveProperty = DependencyProperty.RegisterAttached("Active", typeof(bool), typeof(SwitchMotion), new PropertyMetadata(false, Attach));

	private static readonly DependencyProperty ClockProperty = DependencyProperty.RegisterAttached("Clock", typeof(AnimationClock), typeof(SwitchMotion));

	public static bool GetActive(DependencyObject d)
	{
		return (bool)d.GetValue(ActiveProperty);
	}

	public static void SetActive(DependencyObject d, bool value)
	{
		d.SetValue(ActiveProperty, value);
	}

	internal static AnimationClock? ClockFor(CheckBox box)
	{
		return (AnimationClock)box.GetValue(ClockProperty);
	}

	internal static void Stop(CheckBox box)
	{
		ClockFor(box)?.Controller?.Stop();
		box.ClearValue(ClockProperty);
		if (box.Template?.FindName("thumb", box) is Border border)
		{
			border.ClearValue(UIElement.RenderTransformProperty);
		}
	}

	private static void Attach(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		CheckBox box = d as CheckBox;
		if (box == null)
		{
			return;
		}
		object newValue = e.NewValue;
		if (!(newValue is bool) || !(bool)newValue)
		{
			return;
		}
		double? from = null;
		box.PreviewMouseLeftButtonDown += delegate
		{
			Arm();
		};
		box.PreviewKeyDown += delegate(object _, KeyEventArgs key)
		{
			if (key.Key == Key.Space)
			{
				Arm();
			}
		};
		box.LostKeyboardFocus += delegate
		{
			from = null;
		};
		box.Click += delegate
		{
			double? num = from;
			from = null;
			if (num.HasValue && UiMotion.GetEnabled(box) && box.Template.FindName("thumb", box) is Border border2)
			{
				double num2 = ((!box.IsChecked.HasValue) ? 11 : (box.IsChecked.GetValueOrDefault() ? 22 : 0));
				TranslateTransform translateTransform = (TranslateTransform)(border2.RenderTransform = new TranslateTransform(num2, 0.0));
				AnimationClock animationClock = (AnimationClock)new DoubleAnimation(num.Value, num2, TimeSpan.FromMilliseconds(220.0))
				{
					FillBehavior = FillBehavior.Stop,
					EasingFunction = new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}
				}.CreateClock(hasControllableRoot: true);
				box.SetValue(ClockProperty, animationClock);
				translateTransform.ApplyAnimationClock(TranslateTransform.XProperty, animationClock);
			}
		};
		box.Checked += delegate
		{
			Clear();
		};
		box.Unchecked += delegate
		{
			Clear();
		};
		box.Indeterminate += delegate
		{
			Clear();
		};
		void Arm()
		{
			box.ApplyTemplate();
			if (box.Template.FindName("thumb", box) is Border { RenderTransform: TranslateTransform renderTransform })
			{
				from = renderTransform.X;
			}
		}
		void Clear()
		{
			Stop(box);
		}
	}
}
