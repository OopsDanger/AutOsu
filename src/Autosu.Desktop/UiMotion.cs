using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Autosu.Desktop;

internal static class UiMotion
{
	public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(UiMotion), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits, delegate(DependencyObject target, DependencyPropertyChangedEventArgs args)
	{
		object newValue = args.NewValue;
		if (newValue is bool && !(bool)newValue)
		{
			if (target is MainWindow mainWindow)
			{
				mainWindow.QuietVisuals();
			}
			if (target is CheckBox box)
			{
				SwitchMotion.Stop(box);
			}
		}
	}));

	public static bool GetEnabled(DependencyObject target)
	{
		return (bool)target.GetValue(EnabledProperty);
	}

	public static void SetEnabled(DependencyObject target, bool value)
	{
		target.SetValue(EnabledProperty, value);
	}

	public static bool Allows(bool configured, bool rendering, bool playing, bool highContrast)
	{
		if (configured && !rendering && !playing)
		{
			return !highContrast;
		}
		return false;
	}

	public static DoubleAnimation To(double target, double milliseconds = 160.0)
	{
		return new DoubleAnimation(target, TimeSpan.FromMilliseconds(milliseconds))
		{
			EasingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			}
		};
	}
}
