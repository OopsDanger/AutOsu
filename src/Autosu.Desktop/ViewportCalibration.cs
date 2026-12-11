using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record ViewportCalibration(double ClientWidth, double ClientHeight, double Left, double Top, double Width, double Height, double RenderWidth, double RenderHeight)
{
	public int? Dpi { get; set; }

	public DisplaySettings? Display { get; set; }

	public bool Matches(ClientArea area, DisplaySettings? display)
	{
		if (area.Width == ClientWidth && area.Height == ClientHeight && Dpi == area.Dpi)
		{
			DisplaySettings display2 = Display;
			if ((object)display2 != null && (object)display != null)
			{
				return display2 with
				{
					ReadAt = 0L
				} == display with
				{
					ReadAt = 0L
				};
			}
		}
		return false;
	}

	public ViewportGeometry Apply(double x, double y, double w, double h)
	{
		if (w != ClientWidth || h != ClientHeight)
		{
			throw new InvalidOperationException("游戏尺寸已改变，旧视口校准失效；请重新确认。");
		}
		if (Left < 0.0 || Top < 0.0 || Left + Width > w + 0.01 || Top + Height > h + 0.01)
		{
			throw new ArgumentException("视口必须在游戏客户区内。");
		}
		ViewportGeometry viewportGeometry = new ViewportGeometry(x + Left, y + Top, Width, Height, RenderWidth, RenderHeight);
		viewportGeometry.Validate();
		return viewportGeometry;
	}
}
