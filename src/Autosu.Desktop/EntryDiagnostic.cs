using System.Collections.Generic;
using Autosu.Core;

namespace Autosu.Desktop;

internal sealed record EntryDiagnostic(double Start, double End, Vec Initial, IReadOnlyList<int> AffectedObjects);
