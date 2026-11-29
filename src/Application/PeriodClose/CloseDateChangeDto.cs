using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>Period-close R30: one change of the close date.</summary>
public sealed record CloseDateChangeDto(
    Guid Id,
    string Kind,
    DateOnly? ClosedThroughBefore,
    DateOnly? ClosedThroughAfter,
    string? Note,
    PersonRefDto ChangedBy,
    DateTimeOffset ChangedAt);
