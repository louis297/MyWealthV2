namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Fund-tax-statements R30: the tax summaries of one fund for one tax year, summed.</summary>
public sealed record FundTaxYear
{
    private FundTaxYear()
    {
    }

    public int TaxYear { get; private init; }

    public DateOnly From { get; private init; }

    public DateOnly To { get; private init; }

    public DateOnly? Through { get; private init; }

    public bool Final { get; private init; }

    public bool Complete { get; private init; }

    public IReadOnlyList<FundTaxQuarter> Quarters { get; private init; } = [];

    public IReadOnlyList<UnitHolderTaxSummary> Summaries { get; private init; } = [];

    public int CertificateCount { get; private init; }

    public decimal TotalIncome { get; private init; }

    public decimal TotalTaxCreditsUsed { get; private init; }

    public decimal TaxPaid { get; private init; }

    public TaxAtLowerRates LowerRates { get; private init; } = new(0m, 0m, 0m);

    public decimal ZeroRatedIncome { get; private init; }

    public decimal ZeroRatedForeignTaxCredits { get; private init; }

    public decimal ZeroRatedImputationCredits { get; private init; }

    public decimal ExitedInvestorsTaxPayment { get; private init; }

    public DateOnly InformationDueOn { get; private init; }

    public DateOnly StatementsDueOn { get; private init; }

    public static bool IsFinal(IEnumerable<FundTaxQuarter> quarters) => default;

    public static FundTaxYear Of(IReadOnlyCollection<FundTaxQuarter> quarters) => new();
}
