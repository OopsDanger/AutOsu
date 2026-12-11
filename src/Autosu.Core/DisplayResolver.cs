using System;

namespace Autosu.Core;

public static class DisplayResolver
{
	public static DisplayLayout Resolve(ClientArea client, DisplaySettings settings, DisplayOutput? output = null)
	{
		if (!double.IsFinite(client.X) || !double.IsFinite(client.Y) || !Positive(client.Width) || !Positive(client.Height) || client.Dpi <= 0)
		{
			throw new InvalidOperationException("游戏窗口不可见或客户区读取失败。");
		}
		if (!settings.Fullscreen.HasValue)
		{
			throw new InvalidOperationException("布局读取失败：尚未取得窗口／全屏状态。");
		}
		ViewportGeometry viewportGeometry;
		string source;
		if (settings.Fullscreen == false)
		{
			viewportGeometry = new ViewportGeometry(client.X, client.Y, client.Width, client.Height, client.Width, client.Height);
			source = "Windows physical client area";
		}
		else
		{
			if (!settings.Letterboxing.HasValue)
			{
				throw new InvalidOperationException("布局读取失败：全屏黑边状态未知，请连接自带兼容服务。");
			}
			double fullscreenWidth = settings.FullscreenWidth;
			double fullscreenHeight = settings.FullscreenHeight;
			if (!Positive(fullscreenWidth) || !Positive(fullscreenHeight))
			{
				throw new InvalidOperationException("布局读取失败：全屏配置尺寸无效。");
			}
			if ((object)output != null && (!double.IsFinite(output.X) || !double.IsFinite(output.Y) || !Positive(output.Width) || !Positive(output.Height)))
			{
				throw new InvalidOperationException("布局读取失败：Windows 当前输出尺寸无效。");
			}
			double x = client.X;
			double y = client.Y;
			double width = client.Width;
			double height = client.Height;
			bool flag = (object)output != null && Math.Abs(output.X - client.X) <= 1.0 && Math.Abs(output.Y - client.Y) <= 1.0 && client.Width >= output.Width - 1.0 && client.Height >= output.Height - 1.0 && (settings.Letterboxing.GetValueOrDefault() || SameSize(output.Width, output.Height, fullscreenWidth, fullscreenHeight));
			if (flag)
			{
				x = output.X;
				y = output.Y;
				width = output.Width;
				height = output.Height;
			}
			if (settings.Letterboxing.GetValueOrDefault())
			{
				double? letterboxPositionX = settings.LetterboxPositionX;
				if (letterboxPositionX.HasValue)
				{
					double valueOrDefault = letterboxPositionX.GetValueOrDefault();
					letterboxPositionX = settings.LetterboxPositionY;
					if (letterboxPositionX.HasValue)
					{
						double valueOrDefault2 = letterboxPositionX.GetValueOrDefault();
						if (double.IsFinite(valueOrDefault) && double.IsFinite(valueOrDefault2) && !(Math.Abs(valueOrDefault) > 100.0) && !(Math.Abs(valueOrDefault2) > 100.0))
						{
							if (fullscreenWidth > width + 1.0 || fullscreenHeight > height + 1.0)
							{
								throw new InvalidOperationException("布局读取失败：原生黑边区域超出 Windows 输出区域，等待游戏布局更新。");
							}
							double num = Math.Max(0.0, width - fullscreenWidth) * (1.0 + valueOrDefault / 100.0) / 2.0;
							double num2 = Math.Max(0.0, height - fullscreenHeight) * (1.0 + valueOrDefault2 / 100.0) / 2.0;
							viewportGeometry = new ViewportGeometry(x + num, y + num2, fullscreenWidth, fullscreenHeight, fullscreenWidth, fullscreenHeight);
							source = (flag ? "tosu native letterboxing + Windows source surface" : "tosu native letterboxing + Windows client area");
							goto IL_0432;
						}
					}
				}
				throw new InvalidOperationException("布局读取失败：黑边偏移未知或超出有效范围。");
			}
			if (!SameSize(width, height, fullscreenWidth, fullscreenHeight))
			{
				throw new InvalidOperationException($"全屏布局数据不一致：游戏 {fullscreenWidth:0}×{fullscreenHeight:0}，Windows 输入区域 {width:0}×{height:0}。等待返回游戏并重新读取；未猜测黑边位置。若 Windows 缩放不是 100%，请检查客户端 DPI 感知或改用窗口模式。");
			}
			viewportGeometry = new ViewportGeometry(x, y, width, height, fullscreenWidth, fullscreenHeight);
			source = (flag ? "tosu fullscreen + Windows source surface (panel scaling excluded)" : "tosu fullscreen + Windows client area");
		}
		goto IL_0432;
		IL_0432:
		viewportGeometry.Validate();
		return new DisplayLayout(client, settings, viewportGeometry, source)
		{
			Output = output
		};
	}

	private static bool SameSize(double w, double h, double otherW, double otherH)
	{
		if (Math.Abs(w - otherW) <= 1.0)
		{
			return Math.Abs(h - otherH) <= 1.0;
		}
		return false;
	}

	private static bool Positive(double n)
	{
		if (double.IsFinite(n))
		{
			return n > 0.0;
		}
		return false;
	}
}
