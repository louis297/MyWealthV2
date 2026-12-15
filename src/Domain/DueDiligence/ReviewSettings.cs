using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-review R30: the review settings of a Tenant. Which changes of a Customer's circumstances the firm names
/// as a reason (<see cref="ReviewReasonKind.TaxResidencyChanged"/>, <see cref="ReviewReasonKind.BankAccountName"/>),
/// and after how many months a record at the enhanced level is due again, or none (R10).
/// </summary>
public sealed record ReviewSettings(bool NamesTaxResidencyChanged, bool NamesBankAccountName, int? EnhancedReviewMonths)
{
    public const int MonthsMax = 120;

    public const string ShapeMessage =
        "Review must give changes as a list of TaxResidencyChanged and BankAccountName without a repeat, and enhancedReviewMonths as null or a number from 1 to 120.";

    /// <summary>The kinds a firm may name as a change.</summary>
    public static IReadOnlyList<ReviewReasonKind> ChangeKinds { get; } =
        [ReviewReasonKind.TaxResidencyChanged, ReviewReasonKind.BankAccountName];

    /// <summary>R30: both changes and 12 months. Starting values, not rules of law (R32).</summary>
    public static ReviewSettings Starting { get; } = new(true, true, 12);

    /// <summary>The changes the firm names, in the order of <see cref="ReviewReasonKind"/>.</summary>
    public IReadOnlyList<ReviewReasonKind> Changes => ChangeKinds.Where(Names).ToList();

    /// <summary>Whether the firm names <paramref name="change"/>.</summary>
    public bool Names(ReviewReasonKind change) => change switch
    {
        ReviewReasonKind.TaxResidencyChanged => NamesTaxResidencyChanged,
        ReviewReasonKind.BankAccountName => NamesBankAccountName,
        _ => false
    };

    /// <summary>R30: changes of the two kinds without a repeat, and months of 1 to 120 or none.</summary>
    public static ReviewSettings Create(IReadOnlyCollection<ReviewReasonKind> changes, int? enhancedReviewMonths)
    {
        if (changes is null
            || changes.Any(change => !ChangeKinds.Contains(change))
            || changes.Distinct().Count() != changes.Count
            || !IsMonths(enhancedReviewMonths))
        {
            throw new DomainException(ShapeMessage);
        }

        return new ReviewSettings(
            changes.Contains(ReviewReasonKind.TaxResidencyChanged),
            changes.Contains(ReviewReasonKind.BankAccountName),
            enhancedReviewMonths);
    }

    /// <summary>R30, R31: none, or 1 to 120 months.</summary>
    public static bool IsMonths(int? months) => months is null or (>= 1 and <= MonthsMax);
}
