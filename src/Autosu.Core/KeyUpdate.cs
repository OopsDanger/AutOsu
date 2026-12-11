using System.Collections.Generic;

namespace Autosu.Core;

public sealed record KeyUpdate(int Mask, IReadOnlyList<KeyDispatch> Changes, IReadOnlyList<SkippedKey> Skipped)
{
	public int OmittedSkipped { get; set; }
}
