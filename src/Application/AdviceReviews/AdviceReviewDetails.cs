namespace MyWealthV2.Application.AdviceReviews;

// Advice-review §8.1: the detail of each kind, as the read of a reason returns it and as the reason keeps it.

internal sealed record ScheduledReviewDetail(DateOnly DueOn);

internal sealed record FactFindChangedDetail(int? FromVersion, int ToVersion);

internal sealed record RiskProfileChangedDetail(string? From, string? To, Guid? Assessment);

internal sealed record RiskProfileAgeDetail(Guid Assessment, DateOnly StatedOn, DateOnly DueOn);

internal sealed record AssessmentWithdrawnDetail(Guid Assessment);

internal sealed record SuitedProfilesChangedDetail(
    Guid Recommendation, ReasonPortfolio Portfolio, IReadOnlyList<string> From, IReadOnlyList<string> To);

internal sealed record PortfolioWeightsChangedDetail(Guid Recommendation, ReasonPortfolio Portfolio);

internal sealed record PortfolioDetail(ReasonPortfolio Portfolio);

internal sealed record ReasonPortfolio(Guid Id, string Name);
