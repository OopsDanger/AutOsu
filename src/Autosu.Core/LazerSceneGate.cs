using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class LazerSceneGate
{
	[CompilerGenerated]
	private string _003Chash_003EP;

	[CompilerGenerated]
	private string _003Cversion_003EP;

	[CompilerGenerated]
	private double _003CfirstObject_003EP;

	[CompilerGenerated]
	private long _003CarmedSequence_003EP;

	[CompilerGenerated]
	private ClientArea _003Carea_003EP;

	[CompilerGenerated]
	private Mods _003CexpectedMods_003EP;

	[CompilerGenerated]
	private bool _003CrequireScene_003EP;

	[CompilerGenerated]
	private bool _003CrequireHitKeys_003EP;

	[CompilerGenerated]
	private ControlMode _003Ccontrol_003EP;

	[CompilerGenerated]
	private bool _003CcustomKeys_003EP;

	private bool sawPlayer;

	private LazerPlayfield? previous;

	private string k1;

	private string k2;

	private int samples;

	private long firstAt;

	private long lastAt;

	public LazerSceneGate(string hash, string version, double firstObject, long armedSequence, ClientArea area, Mods expectedMods = Mods.NF, bool requireScene = true, bool requireHitKeys = true, ControlMode control = ControlMode.FullAutomation, bool customKeys = false)
	{
		_003Chash_003EP = hash;
		_003Cversion_003EP = version;
		_003CfirstObject_003EP = firstObject;
		_003CarmedSequence_003EP = armedSequence;
		_003Carea_003EP = area;
		_003CexpectedMods_003EP = expectedMods;
		_003CrequireScene_003EP = requireScene;
		_003CrequireHitKeys_003EP = requireHitKeys;
		_003Ccontrol_003EP = control;
		_003CcustomKeys_003EP = customKeys;
		k1 = "";
		k2 = "";
	}

	public GameSnapshot? Observe(ClockObservation o, long now)
	{
		if (!_003CrequireScene_003EP && ExecutionPolicy.SoftwareInput(_003CexpectedMods_003EP))
		{
			throw new InvalidOperationException("Software gameplay cannot defer scene verification.");
		}
		if (!_003CrequireHitKeys_003EP && !_003CexpectedMods_003EP.HasFlag(Mods.RX))
		{
			throw new InvalidOperationException("Only an explicit native RX scene consumer may omit hit keys.");
		}
		GameSnapshot context = o.Context;
		if (context.State == 5)
		{
			LazerReadiness.RequireSameIdentity(context, _003Chash_003EP, _003Cversion_003EP, _003CexpectedMods_003EP);
			if (sawPlayer)
			{
				throw new InvalidOperationException("Exited before scene became ready.");
			}
			return null;
		}
		if (context.State != 2 || o.Sequence <= _003CarmedSequence_003EP)
		{
			throw new InvalidOperationException("Not a new player scene.");
		}
		if (context.Client != GameClientKind.Lazer || context.Lazer?.Version != _003Cversion_003EP || !context.Hash.Equals(_003Chash_003EP, StringComparison.OrdinalIgnoreCase))
		{
			LazerReadiness.RequireSameIdentity(context, _003Chash_003EP, _003Cversion_003EP, _003CexpectedMods_003EP);
		}
		sawPlayer = true;
		IReadOnlyList<string> readOnlyList = LazerReadiness.Expected(context, _003CexpectedMods_003EP, _003Ccontrol_003EP, songSelect: false, now, _003CrequireScene_003EP, _003CcustomKeys_003EP);
		if (readOnlyList.Any(delegate(string m)
		{
			bool flag;
			switch (m)
			{
			case "hit-keybinds-unavailable":
			case "hit-keys-identical":
			case "lazer-layout-unavailable-or-stale":
			case "lazer-gameplay-transform-unavailable":
			case "mods-or-rate-unconfirmed":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			return !flag;
		}))
		{
			throw new InvalidOperationException("Lazer readiness changed before input: " + string.Join(",", readOnlyList));
		}
		if (readOnlyList.Count > 0)
		{
			previous = null;
			samples = 0;
			return null;
		}
		if (_003CrequireScene_003EP)
		{
			if (!_003CrequireHitKeys_003EP || _003CcustomKeys_003EP || (!string.IsNullOrWhiteSpace(context.K1) && !string.IsNullOrWhiteSpace(context.K2) && !(context.K1 == context.K2)))
			{
				LazerTelemetry lazer = context.Lazer;
				if ((object)lazer != null && lazer.LayoutReady)
				{
					LazerPlayfield playfield = lazer.Playfield;
					if ((object)playfield != null && playfield.Fresh(now))
					{
						goto IL_0203;
					}
				}
			}
			previous = null;
			samples = 0;
			return null;
		}
		goto IL_0203;
		IL_0203:
		double num = ((_003Ccontrol_003EP != ControlMode.KeysOnly) ? 150 : 0);
		double num2 = _003CfirstObject_003EP - num;
		if (_003CfirstObject_003EP < num)
		{
			num2 = _003CfirstObject_003EP;
		}
		if (context.Paused.GetValueOrDefault() && o.Raw > num2)
		{
			previous = null;
			samples = 0;
			lastAt = 0L;
			return null;
		}
		if (!_003CrequireScene_003EP)
		{
			LazerTelemetry? lazer2 = context.Lazer;
			if ((object)lazer2 == null || !lazer2.PlayerActive.GetValueOrDefault() || o.Raw > num2)
			{
				samples = 0;
				lastAt = 0L;
				return null;
			}
			if (samples == 0)
			{
				firstAt = now;
			}
			if (o.Sequence != lastAt)
			{
				lastAt = o.Sequence;
				samples++;
			}
			if (samples < 3 || now - firstAt < 60)
			{
				return null;
			}
			return context;
		}
		LazerPlayfield playfield2 = context.Lazer.Playfield;
		playfield2.Validate(_003Carea_003EP, now);
		if (o.Raw > num2)
		{
			throw new InvalidOperationException((_003Ccontrol_003EP == ControlMode.KeysOnly) ? "开局场地就绪过晚，已停止且未发送游玩输入。" : "开局场地就绪过晚，未发送游玩输入。这张谱面第一个音符太靠近开头，全自动与仅移动来不及把光标接入轨迹；可改用「仅按键」运行。");
		}
		if ((object)previous == null || !playfield2.SameGeometry(previous) || (!_003CcustomKeys_003EP && (k1 != context.K1 || k2 != context.K2)))
		{
			samples = 0;
			firstAt = playfield2.ReadAt;
			lastAt = 0L;
		}
		if (playfield2.ReadAt != lastAt)
		{
			samples++;
			lastAt = playfield2.ReadAt;
		}
		previous = playfield2;
		k1 = context.K1;
		k2 = context.K2;
		if (samples < 3 || playfield2.ReadAt - firstAt < 60)
		{
			return null;
		}
		return context;
	}
}
