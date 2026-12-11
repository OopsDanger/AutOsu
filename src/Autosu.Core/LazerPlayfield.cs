using System;
using System.Linq;

namespace Autosu.Core;

public sealed record LazerPlayfield(double Left, double Top, double Width, double Height, long ReadAt, string Source)
{
	public double RootWidth { get; set; }

	public double RootHeight { get; set; }

	public bool Fresh(long now)
	{
		if (ReadAt > 0 && Math.Abs(now - ReadAt) <= 1500 && Source == "lazer-scene-v1" && new double[6] { Left, Top, Width, Height, RootWidth, RootHeight }.All(double.IsFinite) && Left >= 0.0 && Top >= 0.0 && Width > 0.0 && Height > 0.0 && RootWidth > 0.0 && RootHeight > 0.0)
		{
			return Math.Abs(Width / Height - 1.3333333333333333) < 0.002;
		}
		return false;
	}

	public void Validate(ClientArea client, long now)
	{
		if (!Fresh(now) || !double.IsFinite(RootWidth) || !double.IsFinite(RootHeight) || Math.Abs(RootWidth - client.Width) > 1.0 || Math.Abs(RootHeight - client.Height) > 1.0 || Left + Width > client.Width + 1.0 || Top + Height > client.Height + 1.0)
		{
			throw new InvalidOperationException("Lazer gameplay transform unavailable or outside client area.");
		}
	}

	public bool SameGeometry(LazerPlayfield other, double tolerance = 0.1)
	{
		if (Source == other.Source && Math.Abs(Left - other.Left) <= tolerance && Math.Abs(Top - other.Top) <= tolerance && Math.Abs(Width - other.Width) <= tolerance && Math.Abs(Height - other.Height) <= tolerance && Math.Abs(RootWidth - other.RootWidth) <= tolerance)
		{
			return Math.Abs(RootHeight - other.RootHeight) <= tolerance;
		}
		return false;
	}

	public Vec ToScreen(Vec osu, ClientArea client)
	{
		return new Vec(client.X + Left + osu.X * Width / 512.0, client.Y + Top + osu.Y * Height / 384.0);
	}
}
