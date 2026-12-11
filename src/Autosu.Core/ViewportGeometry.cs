using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

namespace Autosu.Core;

public sealed record ViewportGeometry(double X, double Y, double Width, double Height, double RenderWidth, double RenderHeight)
{
	private (double X, double Y, double S) Field
	{
		get
		{
			Validate();
			double num = Math.Min(RenderWidth / 640.0, RenderHeight / 480.0);
			return (X: (RenderWidth - 512.0 * num) / 2.0, Y: (RenderHeight - 384.0 * num) / 2.0 + 8.0 * num, S: num);
		}
	}

	public void Validate()
	{
		if (new double[6] { X, Y, Width, Height, RenderWidth, RenderHeight }.Any((double v) => !double.IsFinite(v)) || Width <= 0.0 || Height <= 0.0 || RenderWidth <= 0.0 || RenderHeight <= 0.0)
		{
			throw new ArgumentException("游戏视口无效。");
		}
	}

	public Vec ToScreen(Vec p)
	{
		(double, double, double) field = Field;
		return new Vec(X + (field.Item1 + p.X * field.Item3) * Width / RenderWidth, Y + (field.Item2 + p.Y * field.Item3) * Height / RenderHeight);
	}

	public Vec ToOsu(Vec p)
	{
		(double, double, double) field = Field;
		return new Vec(((p.X - X) * RenderWidth / Width - field.Item1) / field.Item3, ((p.Y - Y) * RenderHeight / Height - field.Item2) / field.Item3);
	}

	[CompilerGenerated]
	private bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("X = ");
		builder.Append(X.ToString());
		builder.Append(", Y = ");
		builder.Append(Y.ToString());
		builder.Append(", Width = ");
		builder.Append(Width.ToString());
		builder.Append(", Height = ");
		builder.Append(Height.ToString());
		builder.Append(", RenderWidth = ");
		builder.Append(RenderWidth.ToString());
		builder.Append(", RenderHeight = ");
		builder.Append(RenderHeight.ToString());
		return true;
	}
}
