using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.AdviceReviews;

/// <summary>
/// Advice-review R34: the advice review settings of a Tenant. After how many months advice is due for review (R11), how old a
/// risk profile may be (R14), each a number or none, and which changes the firm names as a reason.
/// </summary>
public sealed class AdviceReviewSettings
{
    public const int MonthsMax = 120;

    public const string ShapeMessage =
        "AdviceReview must give reviewMonths and riskProfileMonths as null or a number from 1 to 120, and kinds as a list of FactFindChanged, RiskProfileChanged, SuitedProfilesChanged, PortfolioWeightsChanged and AssignedWithoutAdvice without a repeat.";

    private AdviceReviewSettings()
    {
    }

    /// <summary>The kinds a firm may name.</summary>
    public static IReadOnlyList<AdviceReviewReasonKind> NamedKinds { get; } =
    [
        AdviceReviewReasonKind.FactFindChanged,
        AdviceReviewReasonKind.RiskProfileChanged,
        AdviceReviewReasonKind.SuitedProfilesChanged,
        AdviceReviewReasonKind.PortfolioWeightsChanged,
        AdviceReviewReasonKind.AssignedWithoutAdvice
    ];

    /// <summary>R34, R35: 12 months, 36 months and the three changes of what advice rests on. Starting values, not rules of law.</summary>
    public static AdviceReviewSettings Starting { get; } = Create(12, 36, [.. NamedKinds.Take(3)]);

    public int? ReviewMonths { get; private init; }

    public int? RiskProfileMonths { get; private init; }

    /// <summary>The kinds the firm names, in the order of <see cref="AdviceReviewReasonKind"/>.</summary>
    public IReadOnlyList<AdviceReviewReasonKind> Kinds { get; private init; } = [];

    /// <summary>Whether the firm names <paramref name="kind"/>.</summary>
    public bool Names(AdviceReviewReasonKind kind) => Kinds.Contains(kind);

    /// <summary>R34: kinds a firm may name without a repeat, and months of 1 to 120 or none.</summary>
    public static AdviceReviewSettings Create(
        int? reviewMonths, int? riskProfileMonths, IReadOnlyCollection<AdviceReviewReasonKind> kinds)
    {
        if (!IsMonths(reviewMonths)
            || !IsMonths(riskProfileMonths)
            || kinds is null
            || kinds.Any(kind => !NamedKinds.Contains(kind))
            || kinds.Distinct().Count() != kinds.Count)
        {
            throw new DomainException(ShapeMessage);
        }

        return new AdviceReviewSettings
        {
            ReviewMonths = reviewMonths,
            RiskProfileMonths = riskProfileMonths,
            Kinds = NamedKinds.Where(kinds.Contains).ToList()
        };
    }

    /// <summary>R34: none, or 1 to 120 months.</summary>
    public static bool IsMonths(int? months) => months is null or (>= 1 and <= MonthsMax);
}
