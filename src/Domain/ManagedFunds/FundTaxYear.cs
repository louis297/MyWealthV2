namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The tax year of a managed fund: the tax summaries of its unit holders, summed under the names of Inland Revenue's annual
/// reconciliation (docs/features/fund-tax-statements.md R3, R30 to R32). In NZD. Worked out when it is asked for and stored nowhere.
/// A year that is not final has the figures of the quarters applied so far.
/// </summary>
public sealed record FundTaxYear
{
    private FundTaxYear()
    {
    }

    /// <summary>Year <c>Y</c> is 1 April <c>Y − 1</c> to 31 March <c>Y</c>, by the dates as they are written.</summary>
    public required int TaxYear { get; init; }

    /// <summary>The first day of its first quarter.</summary>
    public required DateOnly From { get; init; }

    /// <summary>31 March, the period end of the reconciliation too.</summary>
    public required DateOnly To { get; init; }

    /// <summary>The last day of the latest applied quarter; none while no quarter is applied.</summary>
    public required DateOnly? Through { get; init; }

    public required bool Final { get; init; }

    /// <summary>R31: no applied quarter had a day whose income left something out.</summary>
    public required bool Complete { get; init; }

    /// <summary>Every quarter the fund has in the year, oldest first, applied or not.</summary>
    public required IReadOnlyList<FundTaxQuarter> Quarters { get; init; }

    /// <summary>One per Account with a line in an applied quarter, by the Account.</summary>
    public required IReadOnlyList<UnitHolderTaxSummary> Summaries { get; init; }

    public int CertificateCount => Summaries.Count;

    public decimal TotalIncome => Summaries.Sum(summary => summary.AttributedIncome);

    public decimal TotalTaxCreditsUsed => Summaries.Sum(summary => summary.CreditsUsed);

    /// <summary>Above 0 what the fund paid for its unit holders, below 0 what it was credited.</summary>
    public decimal TaxPaid => Summaries.Sum(summary => summary.NetTax);

    /// <summary>The sums over the summaries that have lower rates; 0 each with none.</summary>
    public TaxAtLowerRates LowerRates => new(
        Summaries.Sum(summary => summary.LowerRates?.AttributedIncome ?? 0m),
        Summaries.Sum(summary => summary.LowerRates?.NetTax ?? 0m),
        Summaries.Sum(summary => summary.LowerRates?.CreditsAttributed ?? 0m));

    public decimal ZeroRatedIncome => Summaries.Sum(summary => summary.ZeroRatedIncome);

    public decimal ZeroRatedForeignTaxCredits => Summaries.Sum(summary => summary.ZeroRatedForeignTaxCredits);

    public decimal ZeroRatedImputationCredits => Summaries.Sum(summary => summary.ZeroRatedImputationCredits);

    public decimal ExitedInvestorsTaxPayment => Summaries.Sum(summary => summary.ExitPayment);

    /// <summary>R32: the day the Act names for the investment income information.</summary>
    public DateOnly InformationDueOn => new(TaxYear, 5, 15);

    /// <summary>R32: the day the Act names for the notice to each investor.</summary>
    public DateOnly StatementsDueOn => new(TaxYear, 5, 31);

    /// <summary>R3: the quarter to 31 March is applied, or the one that ends on the last PIE day of the fund, after which it has none
    /// (fund-limits R25). <paramref name="quarters"/>: those of one fund in one tax year.</summary>
    public static bool IsFinal(IEnumerable<FundTaxQuarter> quarters, DateOnly? multiRatePieTo = null)
    {
        ArgumentNullException.ThrowIfNull(quarters);
        return quarters.Any(quarter =>
            quarter.Status == FundTaxQuarterStatus.Applied && (quarter.Quarter == FundTaxRules.LastQuarter || quarter.To == multiRatePieTo));
    }

    /// <summary>R30: the year of <paramref name="quarters"/>, with their lines: every quarter of one fund in one tax year. The only
    /// way to build one.</summary>
    public static FundTaxYear Of(IReadOnlyCollection<FundTaxQuarter> quarters, DateOnly? multiRatePieTo = null)
    {
        ArgumentNullException.ThrowIfNull(quarters);
        if (quarters.Select(quarter => (quarter.ManagedFundId, quarter.TaxYear)).Distinct().Count() != 1)
        {
            throw new DomainException("A fund tax year is of the quarters of one fund in one tax year.");
        }

        var ordered = quarters.OrderBy(quarter => quarter.Quarter).ToList();
        var applied = ordered.Where(quarter => quarter.Status == FundTaxQuarterStatus.Applied).ToList();
        var final = IsFinal(ordered, multiRatePieTo);
        return new FundTaxYear
        {
            TaxYear = ordered[0].TaxYear,
            From = ordered[0].From,
            To = new DateOnly(ordered[0].TaxYear, 3, 31),
            Through = applied.LastOrDefault()?.To,
            Final = final,
            Complete = applied.All(quarter => quarter.Complete),
            Quarters = ordered,
            Summaries = applied.SelectMany(quarter => quarter.Lines)
                .GroupBy(line => line.AccountId)
                .OrderBy(account => account.Key)
                .Select(account => UnitHolderTaxSummary.From([.. account], final))
                .ToList()
        };
    }
}
