using System;

namespace Autosu.Core;

public sealed record KeysOnlyJudgements(int N300, int N100, int N50, int Miss)
{
	public long Count => (long)N300 + (long)N100 + N50 + Miss;

	public double? NativeLostPoints { get; set; }

	public double LostPoints => NativeLostPoints ?? (200.0 * (double)N100 + 250.0 * (double)N50 + 300.0 * (double)Miss);

	public bool Valid(int objects)
	{
		if (N300 >= 0 && N100 >= 0 && N50 >= 0 && Miss >= 0)
		{
			return Count <= objects;
		}
		return false;
	}

	public static KeysOnlyJudgements? From(GameSnapshot snapshot)
	{
		if (snapshot.State != 2 || !snapshot.JudgementsAvailable)
		{
			return null;
		}
		KeysOnlyJudgements keysOnlyJudgements = new KeysOnlyJudgements(snapshot.N300, snapshot.N100, snapshot.N50, snapshot.Misses);
		if (snapshot.Client == GameClientKind.Lazer)
		{
			double accuracy = snapshot.Accuracy;
			if (accuracy > 0.0 && accuracy <= 100.0)
			{
				LazerComponents lazerComponents = snapshot.Lazer?.Components;
				if ((object)lazerComponents != null && lazerComponents.Available)
				{
					double num = (300.0 * (double)keysOnlyJudgements.N300 + 100.0 * (double)keysOnlyJudgements.N100 + 50.0 * (double)keysOnlyJudgements.N50 + (double)(30 * lazerComponents.LargeTicks.Value) + (double)(10 * lazerComponents.SmallTicks.Value) + (double)(150 * lazerComponents.SliderEnds.Value)) * (100.0 / snapshot.Accuracy - 1.0);
					if (double.IsFinite(num) && num >= keysOnlyJudgements.LostPoints - 1E-05)
					{
						keysOnlyJudgements = keysOnlyJudgements with
						{
							NativeLostPoints = Math.Max(0.0, num)
						};
					}
				}
			}
		}
		return keysOnlyJudgements;
	}
}
