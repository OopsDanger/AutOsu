using System;

namespace Autosu.Desktop;

internal sealed record Notice(Guid Id, string Title, string Detail, NoticeKind Kind, double RemainingMs);
