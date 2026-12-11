using System;

namespace Autosu.Core;

public static class ModRules
{
	public static double Rate(Mods mods)
	{
		if ((mods & (Mods.DT | Mods.NC)) == 0)
		{
			if (!mods.HasFlag(Mods.HT))
			{
				return 1.0;
			}
			return 0.75;
		}
		return 1.5;
	}

	public static Mods Normalize(Mods mods)
	{
		if (((uint)mods & 0xDFBF8004u) != 0)
		{
			throw new ArgumentException("Unsupported Mod flags.");
		}
		if (mods.HasFlag(Mods.NC))
		{
			mods |= Mods.DT;
		}
		if (mods.HasFlag(Mods.PF))
		{
			mods |= Mods.SD;
		}
		if (mods.HasFlag(Mods.CM))
		{
			mods |= Mods.AT;
		}
		if (mods.HasFlag(Mods.EZ) && mods.HasFlag(Mods.HR))
		{
			throw new ArgumentException("EZ 与 HR 不能同时开启。");
		}
		if (mods.HasFlag(Mods.HT) && (mods & (Mods.DT | Mods.NC)) != 0)
		{
			throw new ArgumentException("HT 与 DT/NC 不能同时开启。");
		}
		if (mods.HasFlag(Mods.NF) && (mods & (Mods.SD | Mods.PF)) != 0)
		{
			throw new ArgumentException("NF 与 SD/PF 不能同时开启。");
		}
		if ((mods.HasFlag(Mods.AP) ? 1 : 0) + (mods.HasFlag(Mods.RX) ? 1 : 0) + (mods.HasFlag(Mods.AT) ? 1 : 0) > 1)
		{
			throw new ArgumentException("AP、RX、AT/CM 不能同时开启。");
		}
		if ((mods & (Mods.RX | Mods.AP)) != 0 && (mods & (Mods.NF | Mods.SD | Mods.PF)) != 0)
		{
			throw new ArgumentException("AP/RX 与 NF、SD、PF 不能同时开启；请先将失败选项设为正常。");
		}
		if ((mods & (Mods.AT | Mods.AP)) != 0 && mods.HasFlag(Mods.SO))
		{
			throw new ArgumentException("AP、AT/CM 与 SO 不能同时开启。");
		}
		if (mods.HasFlag(Mods.AT) && (mods & (Mods.SD | Mods.PF)) != 0)
		{
			throw new ArgumentException("AT/CM 与 SD/PF 不能同时开启。");
		}
		return mods;
	}
}
