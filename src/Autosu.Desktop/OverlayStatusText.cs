namespace Autosu.Desktop;

internal static class OverlayStatusText
{
	public static (string Headline, OverlayTone Tone) Stage(PreparationStage stage)
	{
		return stage switch
		{
			PreparationStage.WaitingGame => (Headline: "等待游戏连接", Tone: OverlayTone.Neutral), 
			PreparationStage.WaitingFocus => (Headline: "等待游戏前台", Tone: OverlayTone.Neutral), 
			PreparationStage.WaitingStartup => (Headline: "等待游戏启动", Tone: OverlayTone.Neutral), 
			PreparationStage.WaitingSinglePlayer => (Headline: "请进入单人选歌", Tone: OverlayTone.Neutral), 
			PreparationStage.WaitingOffline => (Headline: "需要处理 · 在线状态", Tone: OverlayTone.Warning), 
			PreparationStage.WaitingSession => (Headline: "需要处理 · 会话状态", Tone: OverlayTone.Warning), 
			PreparationStage.WaitingEnglish => (Headline: "需要处理 · 键盘布局", Tone: OverlayTone.Warning), 
			PreparationStage.Ready => (Headline: "准备就绪", Tone: OverlayTone.Active), 
			PreparationStage.Selecting => (Headline: "正在选图", Tone: OverlayTone.Active), 
			PreparationStage.ConfirmingMods => (Headline: "正在设置 Mod", Tone: OverlayTone.Active), 
			PreparationStage.Starting => (Headline: "正在开局", Tone: OverlayTone.Active), 
			PreparationStage.Playing => (Headline: "正在运行", Tone: OverlayTone.Active), 
			PreparationStage.NeedsAttention => (Headline: "需要处理", Tone: OverlayTone.Warning), 
			PreparationStage.Planning => (Headline: "正在规划", Tone: OverlayTone.Active), 
			_ => (Headline: "正在准备", Tone: OverlayTone.Active), 
		};
	}
}
