namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-review §4.3: why the advice of a Customer should be looked at again. The check writes the first nine; a
/// person writes <see cref="RaisedByPerson"/>.</summary>
public enum AdviceReviewReasonKind
{
    ScheduledReview = 0,
    FactFindChanged = 1,
    RiskProfileChanged = 2,
    RiskProfileAge = 3,
    AssessmentWithdrawn = 4,
    SuitedProfilesChanged = 5,
    PortfolioWeightsChanged = 6,
    AssignedWithoutAdvice = 7,
    AdviceNotInForce = 8,
    RaisedByPerson = 9
}
