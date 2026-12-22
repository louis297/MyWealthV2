using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Domain.AdviceRecords;

/// <summary>Advice-assignments R14: which part of the gate an assignment fails, in the order they are looked at.</summary>
public enum AdviceGateFailure
{
    NoRecommendation,
    AnotherPortfolio,
    TooOld,
    NotAccepted
}

/// <summary>Advice-assignments R13: whether a portfolio may be assigned under the advice settings of the Tenant.</summary>
public static class AdviceGate
{
    /// <summary>Null when the assignment is taken, else the first part that fails. <paramref name="recommendation"/> is one that
    /// R6 and R7 allow, or null when none was named.</summary>
    public static AdviceGateFailure? Check(
        AdviceSettings settings, RecommendationState? recommendation, int portfolioId, DateOnly today)
    {
        if (!settings.AssignmentNeedsAdvice)
        {
            return null;
        }

        if (recommendation is null)
        {
            return AdviceGateFailure.NoRecommendation;
        }

        if (!recommendation.Names(portfolioId))
        {
            return AdviceGateFailure.AnotherPortfolio;
        }

        if (recommendation.GivenOn < today.AddMonths(-settings.AdviceMonths))
        {
            return AdviceGateFailure.TooOld;
        }

        return recommendation.Decision is AdviceOutcome.Accepted or AdviceOutcome.AcceptedInPart
            ? null
            : AdviceGateFailure.NotAccepted;
    }
}
