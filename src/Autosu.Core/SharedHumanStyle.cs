using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Autosu.Core;

internal static class SharedHumanStyle
{
	public static readonly SharedStyleData Data = Load();

	private static SharedStyleData Load()
	{
		using Stream utf8Json = typeof(SharedHumanStyle).Assembly.GetManifestResourceStream("Autosu.Core.SharedStyle.json") ?? throw new InvalidOperationException("Shared movement style is missing.");
		SharedStyleData sharedStyleData = JsonSerializer.Deserialize<SharedStyleData>(utf8Json) ?? throw new InvalidOperationException("Shared movement style is invalid.");
		if (sharedStyleData.Contours.Length < 2 || sharedStyleData.Contours.Any((double[] c) => c.Length != 24 || c.Any((double r) => !double.IsFinite(r) || r < 20.0 || r > 180.0)))
		{
			throw new InvalidOperationException("Shared contour validation failed.");
		}
		return sharedStyleData;
	}

	public static double TempoAt(double time, int seed)
	{
		double[] array = Data.Tempo[(uint)seed % (uint)Data.Tempo.Length];
		double num = Math.Max(0.0, time) / 160.0;
		int num2 = (int)num;
		double t = num - (double)num2;
		t = SpinnerTempo.Ease(t);
		return Math.Clamp(array[num2 % array.Length] * (1.0 - t) + array[(num2 + 1) % array.Length] * t, 0.88, 1.12);
	}
}
