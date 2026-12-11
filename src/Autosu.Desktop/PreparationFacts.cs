using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record PreparationFacts(bool Connected, bool ClockFresh, bool StateFresh, int State, int LoginStatus, bool Focused)
{
	public GameSnapshot? Snapshot { get; set; }
}
