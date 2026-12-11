using System.Linq;

namespace Autosu.Core;

public static class HumanSliderPolicy
{
	public static HumanSliderStrategy[] Select(Beatmap map, Mods mods, bool enabled)
	{
		Beatmap map2 = map;
		HumanSliderStrategy[] array = new HumanSliderStrategy[map2.Objects.Count];
		if (!enabled)
		{
			return array;
		}
		double rate = ModRules.Rate(mods);
		for (int i = 0; i < map2.Objects.Count; i++)
		{
			HitObject hitObject = map2.Objects[i];
			if (hitObject.Kind != ObjectKind.Slider || hitObject.Path == null)
			{
				continue;
			}
			if (Short(hitObject))
			{
				int num = i;
				int j = i;
				while (num > 0 && Short(map2.Objects[num - 1]) && (map2.Objects[num].Start - map2.Objects[num - 1].Start) / rate <= 180.0)
				{
					num--;
				}
				for (; j + 1 < map2.Objects.Count && Short(map2.Objects[j + 1]) && (map2.Objects[j + 1].Start - map2.Objects[j].Start) / rate <= 180.0; j++)
				{
				}
				if (j - num + 1 >= 3)
				{
					array[i] = HumanSliderStrategy.HeadOnly;
					continue;
				}
			}
			if (hitObject.Path.Points.All((Vec p) => p.Length <= map2.Radius * 0.65))
			{
				array[i] = HumanSliderStrategy.HeadHold;
			}
			else
			{
				if ((hitObject.End - hitObject.Start) / rate < 350.0)
				{
					continue;
				}
				int num2 = 0;
				Vec vec = hitObject.Path.At(0.0);
				Vec vec2 = new Vec(0.0, 0.0);
				for (int k = 1; k <= 80; k++)
				{
					Vec vec3 = hitObject.Path.At((double)k / 80.0);
					Vec vec4 = vec3 - vec;
					if (vec4.Length > 1.0 && vec2.Length > 1.0 && (vec4.X * vec2.X + vec4.Y * vec2.Y) / (vec4.Length * vec2.Length) < 0.2)
					{
						num2++;
					}
					vec2 = vec4;
					vec = vec3;
				}
				if (num2 >= 6)
				{
					array[i] = HumanSliderStrategy.Smoothed;
				}
			}
		}
		return array;
		bool Short(HitObject o)
		{
			if (o.Kind == ObjectKind.Slider)
			{
				return (o.End - o.Start) / rate <= 160.0;
			}
			return false;
		}
	}
}
