using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

public sealed class PreciseKeyTimeline
{
	private readonly PlannedKeyInterval[] intervals;

	private readonly List<PlannedKeyInterval> active = new List<PlannedKeyInterval>();

	private readonly PlannedKeyInterval?[] owners = new PlannedKeyInterval[2];

	private int next;

	private double last = double.NegativeInfinity;

	private bool restoring;

	private readonly List<SkippedKey> pending = new List<SkippedKey>();

	private int pendingOmitted;

	private bool started;

	private KeyDispatch? startupHead;

	public PreciseKeyTimeline(IEnumerable<PlannedKeyInterval> intervals)
	{
		this.intervals = intervals.OrderBy((PlannedKeyInterval k) => k.Start).ToArray();
		if (this.intervals.Any(delegate(PlannedKeyInterval k)
		{
			int side = k.Side;
			bool flag = ((side < 0 || side > 1) ? true : false);
			return flag || !double.IsFinite(k.Start + k.End) || k.End <= k.Start;
		}))
		{
			throw new ArgumentException("Invalid key interval.");
		}
	}

	public void Resume(double time)
	{
		if (!double.IsFinite(time))
		{
			throw new ArgumentException("Invalid resume time.");
		}
		active.Clear();
		Array.Clear(owners);
		pending.Clear();
		pendingOmitted = 0;
		next = 0;
		last = time;
		restoring = true;
		while (next < intervals.Length && intervals[next].Start < time)
		{
			PlannedKeyInterval plannedKeyInterval = intervals[next++];
			if (plannedKeyInterval.Kind != 0 && plannedKeyInterval.End > time)
			{
				active.Add(plannedKeyInterval);
			}
			else if (plannedKeyInterval.Kind == ObjectKind.Circle && plannedKeyInterval.End > time)
			{
				if (pending.Count < 1024)
				{
					pending.Add(new SkippedKey(plannedKeyInterval.ObjectIndex, "resume circle skipped"));
				}
				else
				{
					pendingOmitted++;
				}
			}
		}
	}

	public void Start(double time, int firstObject, double latestHeadTime, double minimumHold = 20.0)
	{
		if (started || !double.IsFinite(time + latestHeadTime + minimumHold) || minimumHold <= 0.0)
		{
			throw new InvalidOperationException("Invalid initial key handoff.");
		}
		started = true;
		int num = Array.FindIndex(intervals, (PlannedKeyInterval k) => k.ObjectIndex == firstObject);
		if (num >= 0 && time > intervals[num].Start && time <= latestHeadTime)
		{
			PlannedKeyInterval plannedKeyInterval = intervals[num];
			startupHead = new KeyDispatch(plannedKeyInterval.ObjectIndex, plannedKeyInterval.Side, Down: true, plannedKeyInterval.Start, "startup head within hit window");
			intervals[num] = plannedKeyInterval with
			{
				Start = time,
				End = Math.Max(plannedKeyInterval.End, time + minimumHold)
			};
			Array.Sort(intervals, (PlannedKeyInterval a, PlannedKeyInterval b) => a.Start.CompareTo(b.Start));
		}
		Resume(time);
	}

	public KeyUpdate Update(double time)
	{
		if (!double.IsFinite(time) || time < last)
		{
			throw new ArgumentException("Key timeline rewound without Resume.");
		}
		List<KeyDispatch> list = new List<KeyDispatch>();
		List<SkippedKey> skipped = new List<SkippedKey>(pending);
		int omitted = pendingOmitted;
		pending.Clear();
		pendingOmitted = 0;
		active.RemoveAll((PlannedKeyInterval k) => k.End <= time);
		int num = next;
		while (next < intervals.Length && intervals[next].Start <= time)
		{
			next++;
		}
		PlannedKeyInterval plannedKeyInterval = null;
		for (int num2 = next - 1; num2 >= num; num2--)
		{
			if (intervals[num2].Kind == ObjectKind.Circle && intervals[num2].End > time)
			{
				plannedKeyInterval = intervals[num2];
				break;
			}
		}
		for (int j = num; j < next; j++)
		{
			PlannedKeyInterval i = intervals[j];
			if (i.End <= time)
			{
				Skip(i.ObjectIndex, "expired interval");
			}
			else if (i.Kind == ObjectKind.Circle && i != plannedKeyInterval)
			{
				Skip(i.ObjectIndex, "backlog circle");
			}
			else if (active.Any((PlannedKeyInterval a) => a.Side == i.Side) || intervals.Any((PlannedKeyInterval a) => a.Side == i.Side && a.Start < i.Start && a.End > i.Start))
			{
				Skip(i.ObjectIndex, "finger overlap");
			}
			else
			{
				active.Add(i);
			}
		}
		int num3 = 0;
		int side;
		for (side = 0; side < 2; side++)
		{
			PlannedKeyInterval plannedKeyInterval2 = active.FirstOrDefault((PlannedKeyInterval k) => k.Side == side);
			PlannedKeyInterval plannedKeyInterval3 = owners[side];
			if ((object)plannedKeyInterval3 != null && plannedKeyInterval3 != plannedKeyInterval2)
			{
				list.Add(new KeyDispatch(plannedKeyInterval3.ObjectIndex, side, Down: false, plannedKeyInterval3.End));
			}
			if ((object)plannedKeyInterval2 != null)
			{
				num3 |= 1 << side;
				if (plannedKeyInterval3 != plannedKeyInterval2)
				{
					KeyDispatch keyDispatch = startupHead;
					list.Add(((object)keyDispatch != null && keyDispatch.ObjectIndex == plannedKeyInterval2.ObjectIndex) ? keyDispatch : new KeyDispatch(plannedKeyInterval2.ObjectIndex, side, Down: true, restoring ? time : plannedKeyInterval2.Start, restoring ? "resume hold" : "scheduled"));
					if (startupHead?.ObjectIndex == plannedKeyInterval2.ObjectIndex)
					{
						startupHead = null;
					}
				}
			}
			owners[side] = plannedKeyInterval2;
		}
		list.Sort((KeyDispatch a, KeyDispatch b) => (a.PlannedTime == b.PlannedTime) ? a.Down.CompareTo(b.Down) : a.PlannedTime.CompareTo(b.PlannedTime));
		restoring = false;
		last = time;
		return new KeyUpdate(num3, list, skipped.ToArray())
		{
			OmittedSkipped = omitted
		};
		void Skip(int index, string reason)
		{
			if (skipped.Count < 1024)
			{
				skipped.Add(new SkippedKey(index, reason));
			}
			else
			{
				omitted++;
			}
		}
	}
}
