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

    /// <summary>The low and the mid rate of Inland Revenue's file layout, whose top rate is <see cref="Top"/>
    /// (docs/features/fund-tax-statements.md R3).</summary>
    public const decimal Low = 10.5m;
    public const decimal Mid = 17.5m;

    /// <summary>The highest of the four: the rate of the model unit holder (docs/features/fund-update.md R3, R12).</summary>
    public const decimal Top = 28m;

    /// <summary>R5: the rates a notice may have, lowest first.</summary>
    public static IReadOnlyList<decimal> All { get; } = [0m, Low, Mid, Default];

    private static readonly IReadOnlyList<decimal> Individual = [Low, Mid, Default];
    private static readonly IReadOnlyList<decimal> Company = [0m];

    /// <summary>R5: the rates a Customer of <paramref name="holderKind"/> may notify, lowest first; none is a Customer with no due
    /// diligence record.</summary>
    public static IReadOnlyList<decimal> For(HolderKind? holderKind) => holderKind switch
    {
        HolderKind.Company => Company,
        HolderKind.Trust => All,
        _ => Individual
    };

    /// <summary>R4: the notice with the latest day on or before <paramref name="day"/>, and among several of one day the one that
    /// was recorded last.</summary>
    public static InvestorRateNotice? LatestOn(IEnumerable<InvestorRateNotice> notices, DateOnly day) =>
        notices.Where(notice => notice.NotifiedOn <= day)
            .OrderBy(notice => notice.NotifiedOn).ThenBy(notice => notice.RecordedAt).ThenBy(notice => notice.Id)
            .LastOrDefault();

    /// <summary>R6: the rate of a Customer for every day of a quarter that ends on <paramref name="to"/>.</summary>
    public static InvestorRate OfQuarter(CustomerTaxProfile profile, IEnumerable<InvestorRateNotice> notices, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.TaxResidency == TaxResidency.Overseas)
        {
            return new InvestorRate(Default, InvestorRateBasis.NonResident, null);
        }

        if (!profile.IrdNumberHeld)
        {
            return new InvestorRate(Default, InvestorRateBasis.NoIrdNumber, null);
        }

        return LatestOn(notices, to) is { } notice
            ? new InvestorRate(notice.RatePercent, InvestorRateBasis.Notified, notice)
            : new InvestorRate(Default, InvestorRateBasis.NotNotified, null);
    }
}
