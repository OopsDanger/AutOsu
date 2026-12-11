using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public sealed class CursorJoin
{
	private readonly Vec p;

	private readonly Vec c1;

	private readonly Vec c2;

	private readonly Vec c3;

	private readonly Vec c4;

	private readonly Vec c5;

	public double Start { get; }

	public double End { get; }

	public IReadOnlyList<int> MissedObjects { get; private init; } = Array.Empty<int>();


	private CursorJoin(double start, double duration, Vec from, Vec to, Vec endVelocity, Vec endAcceleration)
	{
		Start = start;
		End = start + duration;
		p = from;
		Vec vec = to - from;
		Vec vec2 = endVelocity * duration;
		Vec vec3 = endAcceleration * (duration * duration);
		c1 = new Vec(0.0, 0.0);
		c2 = new Vec(0.0, 0.0);
		c3 = vec * 10.0 - vec2 * 4.0 + vec3 * 0.5;
		c4 = vec * -15.0 + vec2 * 7.0 - vec3;
		c5 = vec * 6.0 - vec2 * 3.0 + vec3 * 0.5;
	}

	public Vec At(double time)
	{
		double num = Math.Clamp((time - Start) / (End - Start), 0.0, 1.0);
		return p + c1 * num + c2 * (num * num) + c3 * (num * num * num) + c4 * (num * num * num * num) + c5 * (num * num * num * num * num);
	}

	public static CursorJoin Build(PlayPlan plan, Vec initial, double start, bool allowLateOpening = false)
	{
		PlayPlan plan2 = plan;
		return Build(plan2.Map, plan2.Profile, plan2.Mods, plan2.PerceivedTimes, plan2.MovementStarts, (plan2.KeyIntervals.Count > 0) ? ((IReadOnlyList<(int Index, double Time)>)plan2.KeyIntervals.Select((PlannedKeyInterval k) => (ObjectIndex: k.ObjectIndex, Start: k.Start)).ToArray()) : ((IReadOnlyList<(int Index, double Time)>)plan2.Map.Objects.Select((HitObject o) => (Index: o.Index, Start: o.Start)).ToArray()), (double t) => plan2.At(t).Position, initial, start, allowLateOpening);
	}

	public static CursorJoin Build(AimOnlyPlan plan, Vec initial, double start, bool allowLateOpening = false)
	{
		return Build(plan.Map, plan.Profile, plan.Mods, plan.PerceivedTimes, plan.MovementStarts, plan.Map.Objects.Select((HitObject o) => (Index: o.Index, Start: o.Start)).ToArray(), plan.At, initial, start, allowLateOpening);
	}

	private static CursorJoin Build(Beatmap map, HumanProfile profile, Mods mods, IReadOnlyList<double> perceived, IReadOnlyList<double> movementStarts, IReadOnlyList<(int Index, double Time)> anchors, Func<double, Vec> positionAt, Vec initial, double start, bool allowLateOpening)
	{
		IReadOnlyList<double> perceived2 = perceived;
		IReadOnlyList<double> movementStarts2 = movementStarts;
		Func<double, Vec> positionAt2 = positionAt;
		HumanProfile profile2 = profile;
		IReadOnlyList<(int Index, double Time)> anchors2 = anchors;
		if (!initial.IsFinite || !double.IsFinite(start))
		{
			throw new ArgumentException("Invalid cursor entry.");
		}
		double requestedStart = start;
		if (perceived2.Count > 0)
		{
			start = Math.Max(start, perceived2[0]);
		}
		double num = anchors2.Min(((int Index, double Time) a) => a.Time);
		double rate = ModRules.Rate(mods);
		double num2 = Vec.Distance(initial, positionAt2(start));
		double num3 = ((profile2.TravelMaxSpeed > 0.0) ? Math.Min(profile2.MaxSpeed, profile2.TravelMaxSpeed) : profile2.MaxSpeed);
		HitObject hitObject = map.Objects.FirstOrDefault();
		if (hitObject != null && hitObject.Kind != ObjectKind.Spinner && (start <= hitObject.Start || (allowLateOpening && start <= hitObject.Start + ClientRules.Window(map, 50) - 2.0 * rate)))
		{
			double num4 = 1000.0 * rate * Math.Max(0.008, Math.Max(1.875 * Vec.Distance(initial, hitObject.Position) / (num3 * 0.7), Math.Sqrt(5.774 * Vec.Distance(initial, hitObject.Position) / (profile2.MaxAcceleration * 0.5))));
			double num5 = hitObject.Start + ClientRules.Window(map, 50) - 2.0 * rate;
			int num6 = 0;
			while (num6 < 24)
			{
				double arrival = Math.Max(num - 20.0 * rate, start + num4);
				if (arrival > num5)
				{
					break;
				}
				if (!Enumerable.Range(0, perceived2.Count).Any((int i) => perceived2[i] > start && movementStarts2[i] <= arrival + 8.0))
				{
					Vec vec = positionAt2(arrival);
					if (!(Vec.Distance(vec, hitObject.Position) > map.Radius * 0.8))
					{
						CursorJoin entry2 = Create(start, arrival - start, vec);
						if (Valid(entry2))
						{
							return WithMisses(entry2);
						}
					}
				}
				num6++;
				num4 *= 1.2;
			}
		}
		double num7 = 1000.0 * rate * Math.Max(0.3, Math.Max(1.875 * num2 / (num3 * 0.7), Math.Sqrt(5.774 * num2 / (profile2.MaxAcceleration * 0.5))));
		if (start < num - 20.0 * rate)
		{
			double num8 = num - 20.0 * rate;
			num2 = Vec.Distance(initial, positionAt2(num8));
			num7 = 1000.0 * rate * Math.Max(0.15, Math.Max(1.875 * num2 / (num3 * 0.7), Math.Sqrt(5.774 * num2 / (profile2.MaxAcceleration * 0.5))));
			start = Math.Max(start, num8 - num7);
			num7 = Math.Max(num7, num8 - start);
		}
		int num9 = 0;
		int num10 = 0;
		while (num10 < 36 && num7 <= 8000.0 * rate)
		{
			double end = start + num7;
			double num11 = start;
			for (int j = 0; j < perceived2.Count; j++)
			{
				if (perceived2[j] > start && movementStarts2[j] <= end + 8.0)
				{
					num11 = Math.Max(num11, perceived2[j]);
				}
			}
			if (num11 > start)
			{
				if (++num9 > Math.Min(128, perceived2.Count + 1))
				{
					throw new InvalidOperationException("轨迹感知接入未收敛，已停止；未放宽运动上限。");
				}
				start = num11;
				continue;
			}
			Vec vec2 = positionAt2(end);
			Vec endVelocity = (positionAt2(end + 4.0) - positionAt2(end - 4.0)) / 8.0;
			Vec endAcceleration = (positionAt2(end + 4.0) - vec2 * 2.0 + positionAt2(end - 4.0)) / 16.0;
			CursorJoin cursorJoin = new CursorJoin(start, num7, initial, vec2, endVelocity, endAcceleration);
			Vec vec3 = initial;
			Vec vec4 = new Vec(0.0, 0.0);
			bool flag = true;
			for (double num12 = start + 4.0; num12 <= end + 8.0; num12 += 4.0)
			{
				Vec vec5 = ((num12 < end) ? cursorJoin.At(num12) : positionAt2(num12));
				double num13 = 0.004 / rate;
				Vec vec6 = (vec5 - vec3) / num13;
				Vec vec7 = (vec6 - vec4) / num13;
				if (!vec5.IsFinite || vec6.Length > profile2.MaxSpeed * 1.001 || vec7.Length > profile2.MaxAcceleration * 1.001)
				{
					flag = false;
					break;
				}
				vec3 = vec5;
				vec4 = vec6;
			}
			if (flag)
			{
				return new CursorJoin(start, num7, initial, vec2, endVelocity, endAcceleration)
				{
					MissedObjects = (from k in anchors2
						where k.Time >= requestedStart && k.Time < end
						select k.Index).ToArray()
				};
			}
			num7 *= 1.25;
			num10++;
		}
		throw new InvalidOperationException("无法在运动上限内平滑接入轨迹，已阻止补点。请从头重新开始此项。");
		CursorJoin Create(double at, double span, Vec to)
		{
			double num16 = at + span;
			return new CursorJoin(at, span, initial, to, (positionAt2(num16 + 4.0) - positionAt2(num16 - 4.0)) / 8.0, (positionAt2(num16 + 4.0) - to * 2.0 + positionAt2(num16 - 4.0)) / 16.0);
		}
		bool Valid(CursorJoin entry)
		{
			Vec vec8 = initial;
			Vec vec9 = new Vec(0.0, 0.0);
			for (double num14 = entry.Start + 4.0; num14 <= entry.End + 8.0; num14 += 4.0)
			{
				Vec vec10 = ((num14 < entry.End) ? entry.At(num14) : positionAt2(num14));
				double num15 = 0.004 / rate;
				Vec vec11 = (vec10 - vec8) / num15;
				Vec vec12 = (vec11 - vec9) / num15;
				if (!vec10.IsFinite || vec11.Length > profile2.MaxSpeed * 1.001 || vec12.Length > profile2.MaxAcceleration * 1.001)
				{
					return false;
				}
				vec8 = vec10;
				vec9 = vec11;
			}
			return true;
		}
		CursorJoin WithMisses(CursorJoin entry)
		{
			CursorJoin entry3 = entry;
			return new CursorJoin(entry3.Start, entry3.End - entry3.Start, initial, positionAt2(entry3.End), (positionAt2(entry3.End + 4.0) - positionAt2(entry3.End - 4.0)) / 8.0, (positionAt2(entry3.End + 4.0) - positionAt2(entry3.End) * 2.0 + positionAt2(entry3.End - 4.0)) / 16.0)
			{
				MissedObjects = (from k in anchors2
					where k.Time >= requestedStart && k.Time < entry3.End
					select k.Index).ToArray()
			};
		}
	}
}
