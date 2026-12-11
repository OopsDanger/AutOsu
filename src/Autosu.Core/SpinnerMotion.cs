using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

internal sealed class SpinnerMotion
{
	private readonly double start;

	private readonly double end;

	private readonly Vec[] points;

	public SpinnerDiagnostic Diagnostic { get; }

	public SpinnerMotion(HitObject spinner, Vec entry, HumanProfile profile, double rate, Random random)
	{
		HumanProfile profile2 = profile;
		start = spinner.Start;
		end = spinner.End;
		double duration = Math.Max(4.0, end - start);
		int sharedSeed;
		SpinnerContours.Sequence shape;
		if (profile2.AdaptiveMotion && profile2.SharedStyle)
		{
			int num = (int)Math.Ceiling(duration / 4.0) + 1;
			points = new Vec[num];
			_ = entry - new Vec(256.0, 192.0);
			sharedSeed = profile2.Seed ^ (int)spinner.Start;
			shape = SpinnerContours.For(profile2).CreateShared(duration / rate, new Random(sharedSeed)) ?? throw new InvalidOperationException("Shared contours are unavailable.");
			double num2 = 0.0;
			double num3 = double.PositiveInfinity;
			for (int i = 0; i < 192; i++)
			{
				double num4 = Math.PI * 2.0 * (double)i / 192.0;
				double num5 = Vec.Distance(shape.At(0.0, num4).Position, entry);
				if (num5 < num3)
				{
					num3 = num5;
					num2 = num4;
				}
			}
			double num6 = Math.Min(90.0, duration / rate * 0.18);
			double num7 = 0.0;
			for (int j = 0; j < num; j++)
			{
				double num8 = Math.Min(duration, j * 4) / rate;
				if (j > 0)
				{
					double num9 = (Math.Min(duration, j * 4) - Math.Min(duration, (j - 1) * 4)) / rate / 1000.0;
					double num10 = SpinnerTempo.Ease(num8 / num6);
					double num11 = num9 * num10;
					double num12 = num11 / 2.0;
					double num13 = Omega(num7, num2);
					double num14 = Omega(num7 + num12 * 1000.0, num2 + num13 * num12);
					double num15 = Omega(num7 + num12 * 1000.0, num2 + num14 * num12);
					double num16 = Omega(num7 + num11 * 1000.0, num2 + num15 * num11);
					num2 += num11 * (num13 + 2.0 * num14 + 2.0 * num15 + num16) / 6.0;
					num7 += num11 * 1000.0;
				}
				points[j] = shape.At(num7, num2).Position;
			}
			MotionPeaks motionPeaks = Measure(points, 0.004 / rate, stationaryEnds: true);
			Diagnostic = new SpinnerDiagnostic(spinner.Index, -1, "shared-hand-style", shape.GestureIndices, UsesHandContours: true, 1.0, 5.8, TurnsPerSecond(points, 0.004 / rate), motionPeaks, motionPeaks, Array.Empty<string>());
			return;
		}
		SpinnerGesture[] array = profile2.SpinnerGestures.Where((SpinnerGesture g) => g.Samples.Length >= 2 && g.Samples.All(delegate(SpinnerSample s)
		{
			if (double.IsFinite(s.Radius + s.TurnsPerSecond))
			{
				double radius = s.Radius;
				if (radius >= 20.0)
				{
					return radius <= 240.0;
				}
				return false;
			}
			return false;
		})).ToArray();
		SpinnerGesture[] array2 = array.Where(HasTrace).ToArray();
		if (array2.Length != 0)
		{
			array = array2;
		}
		SpinnerGesture[] array3 = array.OrderBy((SpinnerGesture g) => Math.Abs(Math.Log(Math.Max(1.0, g.DurationMs) / (duration / rate)))).ToArray();
		SpinnerGesture gesture = ((array3.Length == 0) ? null : array3[random.Next(Math.Min(2, array3.Length))]);
		if (array3.Length != 0 && Math.Abs(array3[0].DurationMs - duration / rate) < 10.0)
		{
			gesture = array3[0];
		}
		int num17 = profile2.Seed ^ (int)spinner.Start ^ 0x5350494E;
		SpinnerContours.Sequence sequence = (((object)gesture != null && HasTrace(gesture)) ? SpinnerContours.For(profile2).Create(gesture, duration / rate, new Random(num17)) : null);
		SpinnerTempo.Sequence tempo = new SpinnerTempo.Sequence(gesture, array, duration / rate, new Random(num17 ^ 0x54454D50));
		MotionPeaks motionPeaks2 = Measure(CreatePoints(gesture, entry, duration, rate, 1.0, sequence, tempo, null), 0.004 / rate);
		points = Create(1.0);
		MotionPeaks motionPeaks3 = Measure(points, 0.004 / rate, stationaryEnds: true);
		double num18 = 1.0;
		if (!Fits(motionPeaks3))
		{
			num18 = 0.0;
			points = Create(0.0);
			motionPeaks3 = Measure(points, 0.004 / rate, stationaryEnds: true);
			if (!Fits(motionPeaks3))
			{
				throw new InvalidOperationException("Stationary spinner contour exceeds motion limits.");
			}
			for (int num19 = 63; num19 >= 0; num19--)
			{
				double num20 = (double)num19 / 64.0;
				Vec[] path = Create(num20);
				MotionPeaks motionPeaks4 = Measure(path, 0.004 / rate, stationaryEnds: true);
				if (Fits(motionPeaks4))
				{
					num18 = num20;
					points = path;
					motionPeaks3 = motionPeaks4;
					break;
				}
			}
			double num21 = num18;
			for (int num22 = 15; num22 >= 1; num22--)
			{
				double num23 = num21 + (double)num22 / 1024.0;
				Vec[] path2 = Create(num23);
				MotionPeaks motionPeaks5 = Measure(path2, 0.004 / rate, stationaryEnds: true);
				if (Fits(motionPeaks5))
				{
					num18 = num23;
					points = path2;
					motionPeaks3 = motionPeaks5;
					break;
				}
			}
		}
		List<string> list = new List<string>();
		if (motionPeaks2.Speed > profile2.MaxSpeed * 0.9)
		{
			list.Add("speed");
		}
		if (motionPeaks2.Acceleration > profile2.MaxAcceleration * 0.9)
		{
			list.Add("acceleration");
		}
		if (motionPeaks2.Jerk > profile2.MaxJerk * 0.9)
		{
			list.Add("jerk");
		}
		int num24 = (((object)gesture == null) ? (-1) : Array.IndexOf(profile2.SpinnerGestures, gesture));
		int index = spinner.Index;
		object sourceSample;
		if ((object)gesture != null)
		{
			string sourceReplay = gesture.SourceReplay;
			if (sourceReplay != null && sourceReplay.Length > 0)
			{
				sourceSample = gesture.SourceReplay + ":" + gesture.SourceObjectIndex;
				goto IL_0894;
			}
		}
		sourceSample = ((num24 >= 0) ? $"profile gesture {num24}" : "unlearned fallback");
		goto IL_0894;
		IL_0894:
		Diagnostic = new SpinnerDiagnostic(index, num24, (string)sourceSample, sequence?.GestureIndices ?? Array.Empty<int>(), sequence != null, num18, new SpinnerTempo(gesture).Mean, TurnsPerSecond(points, 0.004 / rate), motionPeaks2, motionPeaks3, list.ToArray());
		Vec[] Create(double scale)
		{
			return CreatePoints(gesture, entry, duration, rate, scale, sequence, tempo, profile2);
		}
		bool Fits(MotionPeaks d)
		{
			if (d.Speed <= profile2.MaxSpeed * 0.9 && d.Acceleration <= profile2.MaxAcceleration * 0.9)
			{
				return d.Jerk <= profile2.MaxJerk * 0.9;
			}
			return false;
		}
		double Omega(double t, double angle)
		{
			(Vec, Vec, double) tuple = shape.At(t, angle);
			return (double)((SharedHumanStyle.Data.Direction >= 0) ? 1 : (-1)) * Math.Min(6.8, 5.8 * SharedHumanStyle.TempoAt(t, sharedSeed)) * tuple.Item3 / Math.Max(1.0, tuple.Item2.Length);
		}
	}

	private static bool HasTrace(SpinnerGesture g)
	{
		if (g.Trace.Length >= 4)
		{
			return g.Trace.All(delegate(Vec p)
			{
				if (p.IsFinite)
				{
					double num = Vec.Distance(p, new Vec(256.0, 192.0));
					if (num >= 25.0)
					{
						return num <= 400.0;
					}
					return false;
				}
				return false;
			});
		}
		return false;
	}

	internal static MotionPeaks RequiredLimits(SpinnerGesture gesture)
	{
		if (!HasTrace(gesture))
		{
			return Measure(CreatePoints(gesture, new Vec(456.0, 192.0), gesture.DurationMs, 1.0, 1.0, null, new SpinnerTempo.Sequence(gesture, new _003C_003Ez__ReadOnlySingleElementList<SpinnerGesture>(gesture), gesture.DurationMs, new Random(1)), null), 0.004);
		}
		Vec[] trace = gesture.Trace;
		double[] values2 = trace.Select((Vec p) => Vec.Distance(p, new Vec(256.0, 192.0))).ToArray();
		double[] array = new double[trace.Length];
		array[0] = Math.Atan2(trace[0].Y - 192.0, trace[0].X - 256.0);
		for (int i = 1; i < trace.Length; i++)
		{
			array[i] = array[i - 1] + Math.IEEERemainder(Math.Atan2(trace[i].Y - 192.0, trace[i].X - 256.0) - array[i - 1], Math.PI * 2.0);
		}
		int num = (int)Math.Ceiling(gesture.DurationMs / 4.0) + 1;
		Vec[] array2 = new Vec[num];
		double num2 = 0.0;
		double num3 = Math.Min(350.0, gesture.DurationMs * 0.28);
		for (int j = 0; j < num; j++)
		{
			if (j > 0)
			{
				double num4 = ((double)j - 0.5) * 4.0;
				num2 += 4.0 * SpinnerTempo.Ease(num4 / num3) * SpinnerTempo.Ease((gesture.DurationMs - num4) / num3);
			}
			double num5 = num2 / 20.0;
			int lo = (int)num5;
			double t = num5 - (double)lo;
			double num6 = Spline(values2);
			double num7 = Spline(array);
			array2[j] = new Vec(256.0, 192.0) + new Vec(Math.Cos(num7), Math.Sin(num7)) * num6;
			double Spline(double[] values)
			{
				double[] values3 = values;
				return (P(-1) * Math.Pow(1.0 - t, 3.0) + P(0) * (3.0 * t * t * t - 6.0 * t * t + 4.0) + P(1) * (-3.0 * t * t * t + 3.0 * t * t + 3.0 * t + 1.0) + P(2) * t * t * t) / 6.0;
				double P(int offset)
				{
					return values3[Math.Clamp(lo + offset, 0, values3.Length - 1)];
				}
			}
		}
		return Measure(array2, 0.004, stationaryEnds: true);
	}

	internal static MotionPeaks Measure(IReadOnlyList<Vec> path, double dt, bool stationaryEnds = false)
	{
		double num = 0.0;
		double num2 = 0.0;
		double num3 = 0.0;
		Vec vec = path[0];
		Vec vec2 = new Vec(0.0, 0.0);
		Vec vec3 = new Vec(0.0, 0.0);
		for (int i = 1; i < path.Count + (stationaryEnds ? 3 : 0); i++)
		{
			Vec vec4 = path[Math.Min(i, path.Count - 1)];
			Vec vec5 = (vec4 - vec) / dt;
			num = Math.Max(num, vec5.Length);
			Vec vec6 = (vec5 - vec2) / dt;
			if (i > 1 || stationaryEnds)
			{
				num2 = Math.Max(num2, vec6.Length);
			}
			if (i > 2 || stationaryEnds)
			{
				num3 = Math.Max(num3, (vec6 - vec3).Length / dt);
			}
			vec2 = vec5;
			vec3 = vec6;
			vec = vec4;
		}
		return new MotionPeaks(num, num2, num3);
	}

	internal static double TurnsPerSecond(IReadOnlyList<Vec> points, double dt)
	{
		int num = Math.Min(points.Count - 2, (int)Math.Ceiling(0.5 / dt));
		int num2 = Math.Max(num + 1, points.Count - 1 - (int)Math.Ceiling(0.4 / dt));
		double num3 = 0.0;
		for (int i = num + 1; i <= num2; i++)
		{
			Vec vec = points[i - 1] - new Vec(256.0, 192.0);
			Vec vec2 = points[i] - new Vec(256.0, 192.0);
			num3 += Math.IEEERemainder(Math.Atan2(vec2.Y, vec2.X) - Math.Atan2(vec.Y, vec.X), Math.PI * 2.0) / (Math.PI * 2.0);
		}
		return Math.Abs(num3) / ((double)(num2 - num) * dt);
	}

	private static Vec[] CreatePoints(SpinnerGesture? gesture, Vec entry, double duration, double rate, double scale, SpinnerContours.Sequence? sequence, SpinnerTempo.Sequence tempo, HumanProfile? limits)
	{
		SpinnerContours.Sequence sequence2 = sequence;
		SpinnerGesture gesture2 = gesture;
		SpinnerTempo.Sequence tempo2 = tempo;
		int num = (int)Math.Ceiling(duration / 4.0) + 1;
		Vec[] array = new Vec[num];
		double num2 = 0.0;
		Vec vec = entry - new Vec(256.0, 192.0);
		double num3 = ((vec.Length > 1.0) ? Math.Atan2(vec.Y, vec.X) : 0.0);
		double direction = (((object)gesture2 == null) ? 1 : Math.Sign(Statistics.Percentile(gesture2.Samples.Select((SpinnerSample s) => s.TurnsPerSecond), 0.5)));
		if (direction == 0.0)
		{
			direction = 1.0;
		}
		double num4 = Math.Min(350.0, duration / rate * 0.28);
		for (int i = 0; i < num; i++)
		{
			double num5 = Math.Min(duration, i * 4) / rate;
			if (i > 0)
			{
				double num6 = Math.Min(duration, (i - 1) * 4) / rate;
				double num7 = (num5 - num6) / 1000.0 * scale;
				double num8 = num7 * 0.5;
				double num9 = Omega(num2, num3);
				double num10 = Omega(num2 + num8 * 1000.0, num3 + num9 * num8);
				double num11 = Omega(num2 + num8 * 1000.0, num3 + num10 * num8);
				double num12 = Omega(num2 + num7 * 1000.0, num3 + num11 * num7);
				num3 += num7 * (num9 + 2.0 * num10 + 2.0 * num11 + num12) / 6.0;
				num2 += num7 * 1000.0;
			}
			array[i] = Shape(num2, num3).Position;
		}
		if ((object)limits == null)
		{
			return array;
		}
		SpinnerRetiming spinnerRetiming = new SpinnerRetiming(array, 0.004 / rate, duration / 1000.0 / rate, limits);
		Vec[] array2 = new Vec[num];
		double num13 = 0.0;
		for (int j = 0; j < num; j++)
		{
			if (j > 0)
			{
				double num14 = Math.Min(duration, (j - 1) * 4) / rate;
				double num15 = Math.Min(duration, j * 4) / rate;
				double num16 = (num14 + num15) * 0.5;
				num13 += (num15 - num14) / 1000.0 * SpinnerTempo.Ease(num16 / num4) * SpinnerTempo.Ease((duration / rate - num16) / num4);
			}
			array2[j] = spinnerRetiming.At(num13);
		}
		return array2;
		double Omega(double at, double angle)
		{
			(Vec, Vec, double) tuple = Shape(at, angle);
			return direction * tempo2.At(at) * tuple.Item3 / Math.Max(1.0, tuple.Item2.Length);
		}
		(Vec Position, Vec Derivative, double Perimeter) Shape(double at, double angle)
		{
			if (sequence2 != null)
			{
				return sequence2.At(at, angle);
			}
			double num17 = (((object)gesture2 == null) ? 85.0 : Statistics.Percentile(gesture2.Samples.Select((SpinnerSample s) => s.Radius), 0.5));
			return (Position: new Vec(256.0, 192.0) + new Vec(Math.Cos(angle), Math.Sin(angle)) * num17, Derivative: new Vec(0.0 - Math.Sin(angle), Math.Cos(angle)) * num17, Perimeter: Math.PI * 2.0 * num17);
		}
	}

	public Vec At(double time)
	{
		double num = Math.Clamp((time - start) / 4.0, 0.0, points.Length - 1);
		int num2 = (int)num;
		if (num2 + 1 >= points.Length || time >= end)
		{
			return points[^1];
		}
		return Vec.Lerp(points[num2], points[num2 + 1], num - (double)num2);
	}
}
