using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-enhanced R13 to R15: the indicators of a Customer's record.</summary>
public static class DueDiligenceIndicators
{
    public static IReadOnlyList<DueDiligenceIndicator> Of(DueDiligenceRecord? record, TaxResidency? taxResidency) => [];

    public static IReadOnlyList<string> Names(IReadOnlyList<DueDiligenceIndicator> indicators, bool readsRating) => [];
}
