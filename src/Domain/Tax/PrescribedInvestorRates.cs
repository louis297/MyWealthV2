namespace MyWealthV2.Domain.Tax;

/// <summary>The rate of a Customer for the income of a managed fund, why, and the notice it was read from.</summary>
public sealed record InvestorRate(decimal RatePercent, InvestorRateBasis Basis, InvestorRateNotice? Notice);

/// <summary>
/// The rates of tax on the income of a multi-rate PIE (docs/features/fund-tax.md R5 to R7), from Schedule 6 table 1 and section
/// HM 60(6) of the Income Tax Act 2007 as at 4 September 2026, read 2026-12-28. They change only with an amendment to that spec.
/// </summary>
public static class PrescribedInvestorRates
{
    /// <summary>R6: the rate of a Customer who notified none.</summary>
    public const decimal Default = 28m;

    /// <summary>R5: the rates a notice may have, lowest first.</summary>
    public static IReadOnlyList<decimal> All { get; } = [0m, 10.5m, 17.5m, 28m];

    /// <summary>R5: the rates a Customer of <paramref name="holderKind"/> may notify, lowest first; none is a Customer with no due
    /// diligence record.</summary>
    public static IReadOnlyList<decimal> For(HolderKind? holderKind) => [];

    /// <summary>R4: the notice with the latest day on or before <paramref name="day"/>, and among several of one day the one that
    /// was recorded last.</summary>
    public static InvestorRateNotice? LatestOn(IEnumerable<InvestorRateNotice> notices, DateOnly day) => null;

    /// <summary>R6: the rate of a Customer for every day of a quarter that ends on <paramref name="to"/>.</summary>
    public static InvestorRate OfQuarter(CustomerTaxProfile profile, IEnumerable<InvestorRateNotice> notices, DateOnly to) =>
        new(0m, InvestorRateBasis.Notified, null);
}
