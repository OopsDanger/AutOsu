using System;

namespace Autosu.Core;

public static class ExecutionPolicy
{
	public static void Validate(ControlMode control, Mods mods)
	{
		if (!Enum.IsDefined(control))
		{
			throw new ArgumentException("操作方式无效。");
		}
		mods = ModRules.Normalize(mods);
		if (control != 0 && !SoftwareInput(mods))
		{
			throw new ArgumentException(((control == ControlMode.AimOnly) ? "仅移动光标" : "仅按键") + "与 AP／RX／AT／CM 互斥：" + ModSelection.Format(mods));
		}
	}

	public static ExecutionStrategy For(Mods mods)
	{
		mods = ModRules.Normalize(mods);
		if ((mods & (Mods.AT | Mods.CM)) == 0)
		{
			if ((mods & (Mods.RX | Mods.AP)) == 0)
			{
				return ExecutionStrategy.Software;
			}
			return ExecutionStrategy.Practice;
		}
		return ExecutionStrategy.Watching;
	}

	public static bool SoftwareInput(Mods mods)
	{
		return For(mods) == ExecutionStrategy.Software;
	}

	public static string Description(Mods mods)
	{
		return ModSelection.FromMods(mods).Special switch
		{
			"AP" => "AP 练习按键 · 游戏瞄准，你来击打", 
			"RX" => "RX 练习瞄准 · 你来移动，游戏击打", 
			"AT" => "AT 客户端自动播放", 
			"CM" => "CM 客户端影院观看", 
			_ => "软件自动操作", 
		};
	}
}
