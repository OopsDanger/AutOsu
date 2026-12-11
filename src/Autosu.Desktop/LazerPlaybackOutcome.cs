using System.Collections.Generic;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record LazerPlaybackOutcome(GameSnapshot State, bool Started, long Moves, long Presses, long Releases, IReadOnlyList<SkippedKey> Skipped);
