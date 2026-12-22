using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>
/// Advice-assignments R10, R13: a recommendation of a given advice record as it is at a moment: what it says to do, the
/// portfolio it names, whether its record is in force (given, not withdrawn and not replaced), the day the record was given
/// and the decision of the Customer, if one is recorded.
/// </summary>
public sealed record RecommendationState(
    AdviceAction Action, int? PortfolioId, bool InForce, DateOnly GivenOn, AdviceOutcome? Decision)
{
    /// <summary>R10, R13: whether it names the portfolio, as an Assign, a Change or a Keep.</summary>
    public bool Names(int portfolioId) => Action != AdviceAction.Remove && PortfolioId == portfolioId;
}
