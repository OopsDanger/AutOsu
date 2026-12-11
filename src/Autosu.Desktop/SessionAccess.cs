using System;
using System.Linq;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class SessionAccess
{
	public static bool Allows(int login, bool offlineOnly)
	{
		if ((login != 256 && login != 65537) || 1 == 0)
		{
			if (!offlineOnly)
			{
				return login == 65793;
			}
			return false;
		}
		return true;
	}

	public static bool Allows(GameSnapshot snapshot, bool offlineOnly)
	{
		int result;
		switch (snapshot.Client)
		{
		case GameClientKind.Stable:
			return Allows(snapshot.LoginStatus, offlineOnly);
		case GameClientKind.Lazer:
		{
			bool flag = !offlineOnly && snapshot.LoginStatus == 0;
			if (flag)
			{
				int state = snapshot.State;
				bool flag2 = ((state == 2 || state == 5 || state == 7) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				int? processId = snapshot.ProcessId;
				if (processId.HasValue && processId.GetValueOrDefault() > 0 && snapshot.Mode == 0 && snapshot.Hash.Length == 32 && snapshot.Hash.All(Uri.IsHexDigit))
				{
					LazerTelemetry lazer = snapshot.Lazer;
					if ((object)lazer != null && lazer.Version == "2026.1117.0")
					{
						processId = lazer.NativeMode;
						if (processId.HasValue && processId.GetValueOrDefault() == 0)
						{
							bool? converted = lazer.Converted;
							if (converted.HasValue)
							{
								result = ((!converted.GetValueOrDefault()) ? 1 : 0);
								goto IL_011f;
							}
						}
					}
					result = 0;
					goto IL_011f;
				}
			}
			result = 0;
			goto IL_011f;
		}
		default:
			{
				return false;
			}
			IL_011f:
			return (byte)result != 0;
		}
	}

	public static string BlockReason(GameSnapshot snapshot, bool offlineOnly)
	{
		if (snapshot.Client != GameClientKind.Lazer)
		{
			return BlockReason(snapshot.LoginStatus, offlineOnly);
		}
		if (!offlineOnly)
		{
			return "lazer 单人会话、客户端版本或谱面身份尚未确认；未发送导航或击打。";
		}
		return "当前状态服务无法确认 lazer 是否离线；如允许沿用当前单人会话，请停止后取消“仅离线运行”。软件不会修改账号或联网设置。";
	}

	public static string BlockReason(int login, bool offlineOnly)
	{
		if (!offlineOnly || login != 65793)
		{
			return $"需要处理：账号连接状态尚未确认（状态码 {login}）。等待状态恢复；未发送导航或击打。";
		}
		return "需要处理：osu! 当前在线。请手动断开 Bancho，或停止队列后取消勾选“仅离线运行”。进入选歌本身不会解除此限制。";
	}
}
