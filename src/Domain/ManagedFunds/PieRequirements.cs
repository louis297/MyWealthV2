namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The numbers that the Income Tax Act 2007 sets for the investors of a multi-rate PIE (docs/features/fund-limits.md R6, R12). They are
/// the Act's and no setting of a fund: they change with an amendment to that spec only.
/// </summary>
public static class PieRequirements
{
    /// <summary>R11: the fewest investors.</summary>
    public const int MinimumInvestors = 20;

    /// <summary>R11: the largest share of the units that one investor may hold.</summary>
    public const int MaximumInvestorInterestPercent = 20;

    /// <summary>R12: from this share on, an investor and an associate count as one person. The platform names those investors and combines
    /// none.</summary>
    public const int AssociateInterestPercent = 5;

    /// <summary>R21: a quarter that starts in the first six months of a PIE, or on the day after them, is disregarded.</summary>
    public static bool IsDisregarded(DateOnly quarterStart, DateOnly multiRatePieFrom) => quarterStart <= multiRatePieFrom.AddMonths(6).AddDays(1);
}
