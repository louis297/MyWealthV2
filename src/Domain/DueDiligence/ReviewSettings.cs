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

    /// <summary>R30: both changes and 12 months. Starting values, not rules of law (R32).</summary>
    public static ReviewSettings Starting { get; } = new(false, false, null);

    /// <summary>The changes the firm names, in the order of <see cref="ReviewReasonKind"/>.</summary>
    public IReadOnlyList<ReviewReasonKind> Changes => [];

    /// <summary>Whether the firm names <paramref name="change"/>.</summary>
    public bool Names(ReviewReasonKind change) => false;

    /// <summary>R30: changes of the two kinds without a repeat, and months of 1 to 120 or none.</summary>
    public static ReviewSettings Create(IReadOnlyCollection<ReviewReasonKind> changes, int? enhancedReviewMonths) =>
        throw new NotImplementedException();
}
