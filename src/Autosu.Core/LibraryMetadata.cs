using System;

namespace Autosu.Core;

public sealed record LibraryMetadata(string Hash, double? OriginalStars, string StarSource, int? DatabaseVersion, double? BpmMin, double? BpmMax, DateTimeOffset FirstSeen);
