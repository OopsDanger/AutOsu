using System.IO;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record Playfield(nint Window, ViewportGeometry Geometry, int Dpi)
{
	public ClientArea? Client { get; set; }

	public DisplaySettings? Settings { get; set; }

	public DisplayOutput? Output { get; set; }

	public string Source { get; set; } = "Windows physical client area";


	public bool OverrideInvalidated { get; set; }

	public LazerPlayfield? LazerField { get; set; }

	public Vec ToScreen(Vec osu)
	{
		LazerPlayfield lazerField = LazerField;
		if ((object)lazerField != null)
		{
			ClientArea client = Client;
			if ((object)client != null)
			{
				return lazerField.ToScreen(osu, client);
			}
		}
		return Geometry.ToScreen(osu);
	}

	public Vec ToOsu(Vec screen)
	{
		LazerPlayfield lazerField = LazerField;
		if ((object)lazerField != null)
		{
			ClientArea client = Client;
			if ((object)client != null)
			{
				return new Vec((screen.X - client.X - lazerField.Left) * 512.0 / lazerField.Width, (screen.Y - client.Y - lazerField.Top) * 384.0 / lazerField.Height);
			}
		}
		return Geometry.ToOsu(screen);
	}

	public static Playfield Read(nint window, ViewportCalibration? calibration = null, DisplaySettings? display = null, WindowDisplayObservation? observation = null)
	{
		WindowDisplayObservation windowDisplayObservation = observation ?? WindowsDisplay.Observe(window);
		windowDisplayObservation.RequireVisible();
		if ((object)display != null && display.Fullscreen.GetValueOrDefault() && (object)windowDisplayObservation.Output == null)
		{
			throw new IOException("Windows 当前全屏输出尚未就绪：" + (windowDisplayObservation.OutputIssue ?? "等待显示模式刷新") + "；未采用缓存或猜测的黑边位置。");
		}
		ClientArea client = windowDisplayObservation.Client;
		double width = client.Width;
		double height = client.Height;
		int dpi = client.Dpi;
		bool flag = (object)calibration != null && !calibration.Matches(client, display);
		DisplayLayout displayLayout = DisplayResolver.Resolve(client, display ?? new DisplaySettings(false, width, height, 0.0, 0.0, null, null, null, 0, 0L), windowDisplayObservation.Output);
		ViewportGeometry viewportGeometry = (((object)calibration != null && !flag) ? calibration.Apply(client.X, client.Y, width, height) : displayLayout.Viewport);
		viewportGeometry.Validate();
		return new Playfield(window, viewportGeometry, dpi)
		{
			Client = client,
			Settings = display,
			Output = displayLayout.Output,
			Source = (((object)calibration != null && !flag) ? "Explicit advanced override" : displayLayout.Source),
			OverrideInvalidated = flag
		};
	}

	public bool SameLayout(Playfield other)
	{
		if ((object)LazerField == null && (object)other.LazerField == null)
		{
			goto IL_003f;
		}
		LazerPlayfield lazerField = LazerField;
		if ((object)lazerField != null)
		{
			LazerPlayfield lazerField2 = other.LazerField;
			if ((object)lazerField2 != null && lazerField.SameGeometry(lazerField2))
			{
				goto IL_003f;
			}
		}
		goto IL_00fa;
		IL_00fa:
		return false;
		IL_003f:
		if (Window == other.Window && Geometry == other.Geometry && Dpi == other.Dpi && Client == other.Client && Source == other.Source && Output == other.Output)
		{
			if ((object)Settings != null || (object)other.Settings != null)
			{
				DisplaySettings settings = Settings;
				if ((object)settings != null)
				{
					DisplaySettings settings2 = other.Settings;
					if ((object)settings2 != null)
					{
						return settings with
						{
							ReadAt = 0L
						} == settings2 with
						{
							ReadAt = 0L
						};
					}
				}
				return false;
			}
			return true;
		}
		goto IL_00fa;
	}
}
