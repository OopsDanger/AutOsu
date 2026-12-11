using System;
using System.Collections.Generic;
using System.Linq;

namespace Autosu.Core;

internal sealed class KeysOnlyAccuracyController
{
	private readonly KeysOnlyPlan plan;

	private readonly KeysOnlyAccuracyPlan policy;

	private readonly Dictionary<int, int> ordinal;

	private readonly Dictionary<int, double> maximumPrefix = new Dictionary<int, double>();

	private readonly Dictionary<int, int> endRank;

	private readonly double[] lossTree;

	private readonly Dictionary<int, double> losses = new Dictionary<int, double>();

	private readonly List<KeysOnlyTimingDiagnostic> decisions = new List<KeysOnlyTimingDiagnostic>();

	private readonly HashSet<string> limits;

	private double predictedLoss;

	private int fallbacks;

	private int unavailable;

	private int decisionCount;

	private bool feedbackAvailable;

	private bool feedbackReset;

	private KeysOnlyJudgements? observed;

	public bool FeedbackAvailable => feedbackAvailable;

	public KeysOnlyAccuracySummary Summary => new KeysOnlyAccuracySummary(policy.Target, policy.TimingReference, observed, fallbacks, unavailable, limits.Order().ToArray(), decisions.ToArray(), decisionCount > decisions.Count)
	{
		FeedbackResetDetected = feedbackReset
	};

	public KeysOnlyAccuracyController(KeysOnlyPlan plan)
	{
		KeysOnlyPlan plan2 = plan;
		this.plan = plan2;
		policy = plan2.Accuracy;
		ordinal = plan2.Targets.Select((TapTarget t, int i) => (Index: t.Object.Index, i: i)).ToDictionary(((int Index, int i) x) => x.Index, ((int Index, int i) x) => x.i);
		endRank = (from t in plan2.Targets
			orderby (plan2.Map.Client != GameClientKind.Lazer) ? t.Object.End : t.Object.Start, t.Object.Index
			select t).Select((TapTarget t, int i) => (Index: t.Object.Index, i: i)).ToDictionary(((int Index, int i) x) => x.Index, ((int Index, int i) x) => x.i + 1);
		double num = 0.0;
		foreach (TapTarget target in plan2.Targets)
		{
			num += ClientRules.MaximumAccuracyPoints(plan2.Map, target.Object);
			maximumPrefix[target.Object.Index] = num;
		}
		lossTree = new double[plan2.Targets.Count + 1];
		limits = new HashSet<string>(policy.Limits);
	}

	public void Feedback(KeysOnlyJudgements? sample)
	{
		if ((object)sample != null && sample.Valid(plan.Targets.Count) && (object)observed != null && (sample.N300 < observed.N300 || sample.N100 < observed.N100 || sample.N50 < observed.N50 || sample.Miss < observed.Miss))
		{
			feedbackReset = true;
			limits.Add("Client judgement counters reset; dynamic target suspended for this attempt.");
		}
		feedbackAvailable = !feedbackReset && (object)sample != null && sample.Valid(plan.Targets.Count) && ((object)observed == null || (sample.N300 >= observed.N300 && sample.N100 >= observed.N100 && sample.N50 >= observed.N50 && sample.Miss >= observed.Miss && sample.LostPoints >= observed.LostPoints - 1E-05));
		if (feedbackAvailable)
		{
			observed = sample;
			return;
		}
		unavailable++;
		limits.Add("Client judgements unavailable or regressed; prioritize 300 until valid feedback returns.");
	}

	public KeysOnlyTiming Choose(HitObject obj)
	{
		if (!feedbackAvailable || policy.Target == 100.0)
		{
			return new KeysOnlyTiming(obj.Index, 300, 0.0);
		}
		double num = 0.0;
		for (int num2 = (int)observed.Count; num2 > 0; num2 -= num2 & -num2)
		{
			num += lossTree[num2];
		}
		double num3 = observed.LostPoints - num;
		int value = SelectValue((1.0 - policy.Target / 100.0) * maximumPrefix[obj.Index] - predictedLoss - num3);
		return new KeysOnlyTiming(obj.Index, value, Delay(value, plan.Map.OD, plan.Map.Client));
	}

	public void Predicted(HitObject obj, int value)
	{
		double num = 300 - value;
		double num2 = num - losses.GetValueOrDefault(obj.Index);
		losses[obj.Index] = num;
		predictedLoss += num2;
		for (int i = endRank[obj.Index]; i < lossTree.Length; i += i & -i)
		{
			lossTree[i] += num2;
		}
	}

	public void Hit(HitObject obj, KeysOnlyTiming? requested, double time, string reason)
	{
		if (obj.Kind == ObjectKind.Circle)
		{
			int num = ClientRules.Timing(time - obj.Start, plan.Map);
			Predicted(obj, num);
			if (reason != "target timing reached")
			{
				fallbacks++;
				limits.Add("Cursor availability or adjacent heads limited a planned timing choice.");
			}
			if (num < (requested?.Value ?? 300))
			{
				limits.Add("Late cursor arrival or input scheduling reduced a timing judgement.");
			}
			decisionCount++;
			if (decisions.Count < 1024)
			{
				decisions.Add(new KeysOnlyTimingDiagnostic(obj.Index, requested?.Value ?? 300, num, reason));
			}
		}
	}

	internal static int SelectValue(double remainingLoss)
	{
		return new int[3] { 300, 100, 50 }.MinBy((int value) => Math.Abs(remainingLoss - (double)(300 - value)));
	}

	internal static double Delay(int value, double od, GameClientKind client = GameClientKind.Stable)
	{
		return value switch
		{
			100 => (ClientRules.Window(od, 300, client) + ClientRules.Window(od, 100, client)) / 2.0, 
			50 => (ClientRules.Window(od, 100, client) + ClientRules.Window(od, 50, client)) / 2.0, 
			_ => 0.0, 
		};
	}

	public static KeysOnlyAccuracyPlan Build(Beatmap map, IReadOnlyList<TapTarget> targets, double target)
	{
		bool flag = !double.IsFinite(target);
		if (!flag)
		{
			bool flag2 = ((target < 0.0 || target > 100.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("目标准确度必须介于 0 与 100。");
		}
		double num = 0.0;
		double num2 = 0.0;
		List<KeysOnlyTiming> list = new List<KeysOnlyTiming>();
		for (int i = 0; i < targets.Count; i++)
		{
			HitObject @object = targets[i].Object;
			num2 += ClientRules.MaximumAccuracyPoints(map, @object);
			int num3 = ((@object.Kind == ObjectKind.Circle) ? SelectValue((1.0 - target / 100.0) * num2 - num) : 300);
			num += (double)(300 - num3);
			list.Add(new KeysOnlyTiming(@object.Index, num3, Delay(num3, map.OD, map.Client)));
		}
		double num4 = 100.0 * (1.0 - num / num2);
		List<string> list2 = new List<string>();
		if (Math.Abs(num4 - target) > 2.0)
		{
			list2.Add("Circle timing alone cannot plan within two percentage points; no intentional misses or slider-component loss.");
		}
		if (map.Client == GameClientKind.Lazer)
		{
			list2.Add("Lazer feedback includes component-weighted loss when consistent native accuracy and component counters are available; otherwise it falls back to head counts.");
		}
		list2.Add("Timing reference assumes successful aim and collection; it is not estimated or measured gameplay accuracy.");
		return new KeysOnlyAccuracyPlan(target, num4, list, list2);
	}
}
