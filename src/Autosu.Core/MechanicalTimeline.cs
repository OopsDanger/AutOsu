using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class MechanicalTimeline
{
	[CompilerGenerated]
	private PlayPlan _003Cplan_003EP;

	private readonly PlannedKeyInterval?[] held;

	private int next;

	private double last;

	private readonly List<SkippedKey> pending;

	private int pendingOmitted;

	private readonly HashSet<int> sent;

	public MechanicalTimeline(PlayPlan plan)
	{
		_003Cplan_003EP = plan;
		held = new PlannedKeyInterval[2];
		last = double.NegativeInfinity;
		pending = new List<SkippedKey>();
		sent = new HashSet<int>();
	}

	public void Resume(double time)
	{
		if (!double.IsFinite(time))
		{
			throw new ArgumentException("Invalid mechanical resume time.");
		}
		Array.Clear(held);
		sent.Clear();
		pending.Clear();
		pendingOmitted = 0;
		next = 0;
		last = time;
		while (next < _003Cplan_003EP.KeyIntervals.Count && _003Cplan_003EP.KeyIntervals[next].Start < time)
		{
			PlannedKeyInterval plannedKeyInterval = _003Cplan_003EP.KeyIntervals[next++];
			if (plannedKeyInterval.Kind != 0 && plannedKeyInterval.End > time)
			{
				held[plannedKeyInterval.Side] = plannedKeyInterval;
			}
			else if (pending.Count < 1024)
			{
				pending.Add(new SkippedKey(plannedKeyInterval.ObjectIndex, "resume expired head"));
			}
			else
			{
				pendingOmitted++;
			}
		}
	}

	public KeyUpdate Update(double time)
	{
		if (!double.IsFinite(time) || time < last)
		{
			throw new ArgumentException("Mechanical timeline rewound.");
		}
		last = time;
		List<KeyDispatch> list = new List<KeyDispatch>();
		List<SkippedKey> skips = new List<SkippedKey>(pending);
		int omitted = pendingOmitted;
		pending.Clear();
		pendingOmitted = 0;
		for (int i = 0; i < 2; i++)
		{
			PlannedKeyInterval plannedKeyInterval = held[i];
			if ((object)plannedKeyInterval != null)
			{
				if (plannedKeyInterval.End <= time)
				{
					list.Add(new KeyDispatch(plannedKeyInterval.ObjectIndex, i, Down: false, plannedKeyInterval.End));
					held[i] = null;
				}
				else if (plannedKeyInterval.Start < time && next > 0 && !sent.Contains(plannedKeyInterval.ObjectIndex))
				{
					list.Add(new KeyDispatch(plannedKeyInterval.ObjectIndex, i, Down: true, time, "resume hold"));
					sent.Add(plannedKeyInterval.ObjectIndex);
				}
			}
		}
		int num = next;
		while (next < _003Cplan_003EP.KeyIntervals.Count && _003Cplan_003EP.KeyIntervals[next].Start <= time)
		{
			next++;
		}
		PlannedKeyInterval plannedKeyInterval2 = null;
		for (int num2 = next - 1; num2 >= num; num2--)
		{
			PlannedKeyInterval plannedKeyInterval3 = _003Cplan_003EP.KeyIntervals[num2];
			if (time - plannedKeyInterval3.Start < ClientRules.Window(_003Cplan_003EP.Map, 300) && (plannedKeyInterval3.Kind == ObjectKind.Circle || plannedKeyInterval3.End > time))
			{
				plannedKeyInterval2 = plannedKeyInterval3;
				break;
			}
		}
		for (int j = num; j < next; j++)
		{
			PlannedKeyInterval plannedKeyInterval4 = _003Cplan_003EP.KeyIntervals[j];
			if (plannedKeyInterval4 != plannedKeyInterval2)
			{
				Skip(plannedKeyInterval4.ObjectIndex, "expired or backlog head");
				continue;
			}
			if ((object)held[plannedKeyInterval4.Side] != null)
			{
				Skip(plannedKeyInterval4.ObjectIndex, "finger overlap");
				continue;
			}
			held[plannedKeyInterval4.Side] = ((plannedKeyInterval4.Kind == ObjectKind.Circle) ? plannedKeyInterval4 with
			{
				End = Math.Max(plannedKeyInterval4.End, time + 2.0 * ModRules.Rate(_003Cplan_003EP.Mods))
			} : plannedKeyInterval4);
			sent.Add(plannedKeyInterval4.ObjectIndex);
			list.Add(new KeyDispatch(plannedKeyInterval4.ObjectIndex, plannedKeyInterval4.Side, Down: true, plannedKeyInterval4.Start));
		}
		list = (from e in list
			orderby e.PlannedTime, e.Down
			select e).ToList();
		return new KeyUpdate((((object)held[0] != null) ? 1 : 0) | (((object)held[1] != null) ? 2 : 0), list, skips)
		{
			OmittedSkipped = omitted
		};
		void Skip(int index, string reason)
		{
			if (skips.Count < 1024)
			{
				skips.Add(new SkippedKey(index, reason));
			}
			else
			{
				omitted++;
			}
		}
	}
}
