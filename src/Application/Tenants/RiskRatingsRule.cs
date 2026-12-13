using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-decision R23, R24: one entry of <c>riskRatings</c> on <c>POST /tenants</c> and
/// <c>PUT /tenants/{id}</c>.</summary>
public sealed class RiskRatingInput
{
    public string? Name { get; init; }

    public string? Band { get; init; }
}

/// <summary>Due-diligence-decision R44: a risk rating on the tenant item.</summary>
public sealed record RiskRatingDto(string Name, string Band);

/// <summary>
/// Due-diligence-decision R23, R24: the shape of <c>riskRatings</c>: 1 to 10 ratings, each with a name of 1 to 50
/// characters once trimmed, used once without regard to case, and a band of Low, Medium or High.
/// </summary>
public static class RiskRatingsRule
{
    public static IRuleBuilderOptions<T, IReadOnlyList<RiskRatingInput>?> MustBeRiskRatings<T>(
        this IRuleBuilder<T, IReadOnlyList<RiskRatingInput>?> rule) =>
        throw new NotImplementedException();

    public static IReadOnlyList<RiskRating> Parse(IReadOnlyList<RiskRatingInput> ratings) =>
        throw new NotImplementedException();
}
