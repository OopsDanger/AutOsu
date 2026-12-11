using System;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class PointerGuidance
{
	internal static string Settings(GameSnapshot state, ControlMode control)
	{
		if (!state.MouseSettingsAvailable)
		{
			return "tosu 未读到完整鼠标设置，请检查状态服务版本与读取能力";
		}
		string text = ((control == ControlMode.KeysOnly) ? "仅按键不移动光标，但需游戏光标与系统光标一致：关闭 Raw Input、灵敏度 1" : "软件移动需关闭 Raw Input、灵敏度 1");
		return ((!state.RawInput && double.IsFinite(state.Sensitivity) && Math.Abs(state.Sensitivity - 1.0) < 0.001) ? "通过；" : "未通过；") + text;
	}

	internal static string? FaultAdvice(string message)
	{
		if (message.Contains("开局场地就绪过晚"))
		{
			return "这张谱面第一个音符太靠近开头：全自动与仅移动来不及把光标接入轨迹，可改用「仅按键」运行。仅按键也报此错时是场地读取太慢，重试或降低游戏负载后再试。";
		}
		if (message.Contains("光标落点") || message.Contains("绝对定位"))
		{
			return "自动移动前将数位板笔移出感应范围，停止其他绝对定位来源；lazer 还需关闭内置平板处理器，再重试。";
		}
		if (message.Contains("lazer-tablet-handler") || message.Contains("内置平板"))
		{
			return "在 lazer 设置 → 输入中关闭内置平板处理器；仅按键也依赖系统光标与游戏光标一致。软件不会替你改设置。";
		}
		if (message.Contains("tosu", StringComparison.OrdinalIgnoreCase) || message.Contains("raw-input-unavailable"))
		{
			return "在“路径与服务状态”检查随包 tosu 与读取能力；未读到设置不等于设置不正确。";
		}
		if (message.Contains("raw-input-enabled") || message.Contains("sensitivity-one-unconfirmed"))
		{
			return "核对状态服务读到的 Raw Input 与灵敏度：已读到但不合格时，在 osu! 中关闭 Raw Input、设灵敏度 1；字段缺失时检查 tosu 读取能力。";
		}
		return null;
	}
}
