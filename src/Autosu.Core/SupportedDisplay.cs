using System;

namespace Autosu.Core;

public static class SupportedDisplay
{
	public static bool Accepts(double width, double height)
	{
		if (double.IsFinite(width) && double.IsFinite(height) && width > 0.0 && height > 0.0 && width <= 3840.0 && height <= 2160.0)
		{
			return Math.Min(Math.Abs(width - height * 16.0 / 9.0), Math.Abs(height - width * 9.0 / 16.0)) <= 1.0;
		}
		return false;
	}

	public static void Require(ViewportGeometry viewport)
	{
		viewport.Validate();
		if (!Accepts(viewport.RenderWidth, viewport.RenderHeight))
		{
			throw new InvalidOperationException($"当前游戏画面 {viewport.RenderWidth:0}×{viewport.RenderHeight:0}（视口 {viewport.Width:0}×{viewport.Height:0}）不受支持。请自行选择 16:9、最高 3840×2160 的游戏分辨率，例如 1280×720、1920×1080 或 2560×1440。");
		}
	}
}
