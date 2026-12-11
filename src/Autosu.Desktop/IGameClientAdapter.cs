using Autosu.Core;

namespace Autosu.Desktop;

internal interface IGameClientAdapter
{
	GameClientKind Kind { get; }

	Beatmap Read(string path, Mods mods);

	void RequireSnapshot(GameSnapshot state, bool software, bool playerScene, ControlMode control = ControlMode.FullAutomation, bool customKeys = false);

	Playfield ReadField(nint window, GameSnapshot state);
}
