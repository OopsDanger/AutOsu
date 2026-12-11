using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autosu.Core;

namespace Autosu.Desktop;

internal static class ClientAdapters
{
	private sealed class StableAdapter : IGameClientAdapter
	{
		public GameClientKind Kind => GameClientKind.Stable;

		public Beatmap Read(string path, Mods mods)
		{
			return ClientRules.Read(path, mods, Kind);
		}

		public void RequireSnapshot(GameSnapshot s, bool software, bool playerScene, ControlMode control = ControlMode.FullAutomation, bool customKeys = false)
		{
			QueueRunner.ValidateSettings(s, software, control, customKeys);
		}

		public Playfield ReadField(nint window, GameSnapshot state)
		{
			return Playfield.Read(window, null, state.Display);
		}
	}

	private sealed class LazerAdapter : IGameClientAdapter
	{
		public GameClientKind Kind => GameClientKind.Lazer;

		public Beatmap Read(string path, Mods mods)
		{
			return ClientRules.Read(path, mods, Kind);
		}

		public void RequireSnapshot(GameSnapshot s, bool software, bool playerScene, ControlMode control = ControlMode.FullAutomation, bool customKeys = false)
		{
			int? processId = s.ProcessId;
			if (!processId.HasValue || processId.GetValueOrDefault() <= 0 || s.Client != Kind || s.Lazer?.Version != "2026.1117.0")
			{
				throw new NotSupportedException("此 lazer 版本尚未验证读取能力，已阻止输入。");
			}
			List<string> list = LazerReadiness.Expected(s, s.Mods, control, s.State == 5, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), playerScene && software, customKeys).ToList();
			if (!software)
			{
				list.RemoveAll(delegate(string x)
				{
					switch (x)
					{
					case "raw-input-enabled":
					case "raw-input-unavailable":
					case "sensitivity-one-unconfirmed":
					case "lazer-tablet-handler-enabled-disable-in-settings-input":
						return true;
					default:
						return false;
					}
				});
			}
			if (list.Count > 0)
			{
				throw new IOException("lazer 状态未就绪：" + string.Join("、", list));
			}
		}

		public Playfield ReadField(nint window, GameSnapshot s)
		{
			WindowDisplayObservation windowDisplayObservation = WindowsDisplay.Observe(window);
			windowDisplayObservation.RequireVisible();
			ClientArea client = windowDisplayObservation.Client;
			LazerPlayfield lazerPlayfield = s.Lazer?.Playfield ?? throw new IOException("lazer 实际场地变换尚未就绪，未使用默认坐标。");
			lazerPlayfield.Validate(client, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
			ViewportGeometry viewportGeometry = new ViewportGeometry(client.X, client.Y, client.Width, client.Height, client.Width, client.Height);
			SupportedDisplay.Require(viewportGeometry);
			return new Playfield(window, viewportGeometry, client.Dpi)
			{
				Client = client,
				Settings = s.Display,
				Output = windowDisplayObservation.Output,
				Source = lazerPlayfield.Source,
				LazerField = lazerPlayfield
			};
		}
	}

	public static IGameClientAdapter For(GameClientKind kind)
	{
		return kind switch
		{
			GameClientKind.Stable => new StableAdapter(), 
			GameClientKind.Lazer => new LazerAdapter(), 
			_ => throw new NotSupportedException("未确认客户端类型，未发送输入。"), 
		};
	}
}
