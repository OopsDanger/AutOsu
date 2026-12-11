using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed class GamePreparation
{
	[CompilerGenerated]
	private IKeyboardLayouts _003Clayouts_003EP;

	[CompilerGenerated]
	private Func<PreparationFacts> _003Cfacts_003EP;

	[CompilerGenerated]
	private Action<PreparationStage, string> _003Creport_003EP;

	[CompilerGenerated]
	private Func<bool> _003Cemergency_003EP;

	[CompilerGenerated]
	private Func<int, CancellationToken, Task>? _003Cdelay_003EP;

	public GamePreparation(IKeyboardLayouts layouts, Func<PreparationFacts> facts, Action<PreparationStage, string> report, Func<bool> emergency, Func<int, CancellationToken, Task>? delay = null)
	{
		_003Clayouts_003EP = layouts;
		_003Cfacts_003EP = facts;
		_003Creport_003EP = report;
		_003Cemergency_003EP = emergency;
		_003Cdelay_003EP = delay;
	}

	public async Task<KeyboardLayoutInfo> WaitAsync(nint window, bool offlineOnly, int timeoutMs, CancellationToken ct)
	{
		PreparationStage? prior = null;
		string priorText = null;
		for (int elapsed = 0; elapsed <= timeoutMs; elapsed += 25)
		{
			ct.ThrowIfCancellationRequested();
			if (_003Cemergency_003EP())
			{
				throw new OperationCanceledException("F12 emergency stop", ct);
			}
			PreparationFacts preparationFacts = _003Cfacts_003EP();
			if (!preparationFacts.Connected || !preparationFacts.StateFresh || preparationFacts.State < 0)
			{
				Stage(PreparationStage.WaitingGame, $"等待游戏状态：连接 {(preparationFacts.Connected ? "正常" : "断开")}，状态 {preparationFacts.State}，状态数据 {(preparationFacts.StateFresh ? "新鲜" : "过期")}；未发送导航或击打。");
			}
			else
			{
				GameSnapshot snapshot = preparationFacts.Snapshot;
				if (!(((object)snapshot != null) ? SessionAccess.Allows(snapshot, offlineOnly) : SessionAccess.Allows(preparationFacts.LoginStatus, offlineOnly)))
				{
					GamePreparation gamePreparation = this;
					int stage2 = (offlineOnly ? 4 : 13);
					GameSnapshot snapshot2 = preparationFacts.Snapshot;
					Stage((PreparationStage)stage2, ((object)snapshot2 != null) ? SessionAccess.BlockReason(snapshot2, offlineOnly) : SessionAccess.BlockReason(preparationFacts.LoginStatus, offlineOnly));
				}
				else if (!preparationFacts.Focused)
				{
					Stage(PreparationStage.WaitingFocus, "等待 osu! 前台焦点。取得焦点后自动继续；F12 可停止。");
				}
				else if (preparationFacts.State != 5)
				{
					Stage(PreparationStage.WaitingSinglePlayer, "请自行进入单人选歌界面；未发送导航或击打。");
				}
				else
				{
					KeyboardLayoutInfo result = _003Clayouts_003EP.Read(window);
					if (result.Handle != 0)
					{
						Stage(PreparationStage.Ready, "单人选歌、连接与键盘布局已确认。");
						return result;
					}
					Stage(PreparationStage.WaitingEnglish, "无法读取游戏键盘布局；未发送输入。");
				}
			}
			await (_003Cdelay_003EP ?? new Func<int, CancellationToken, Task>(Task.Delay))(25, ct);
		}
		Stage(PreparationStage.NeedsAttention, "启动准备超时，队列保留。请处理显示的离线/状态/界面/输入法原因后重新运行。");
		throw new TimeoutException("启动准备需要处理；未开始选图或击打。");
		void Stage(PreparationStage stage, string text)
		{
			if (prior != stage || priorText != text)
			{
				prior = stage;
				priorText = text;
				_003Creport_003EP(stage, text);
			}
		}
	}
}
