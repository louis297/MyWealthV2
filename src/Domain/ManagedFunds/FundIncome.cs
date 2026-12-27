namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// What a managed fund earned on one UTC day, as the platform works it out for tax (docs/features/fund-income.md R7, R18 to R20,
/// R23), with its lines, the run that stored it and when. All in NZD. Never changed after it is stored (R24).
/// </summary>
public class FundIncome
{
    private readonly List<FundIncomeLine> _lines = [];

    private FundIncome()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly Date { get; private set; }

    public int TaxYear { get; private set; }

    public int DaysInTaxYear { get; private set; }

    /// <summary>The fund valuation of the day.</summary>
    public long FundValuationId { get; private set; }

    public decimal AssessableIncome { get; private set; }

    public decimal Deductions { get; private set; }

    public decimal NetAmount { get; private set; }

    /// <summary>R18: above 0 the taxable income of the day, below 0 its tax loss.</summary>
    public decimal TaxableAmount { get; private set; }

    /// <summary>R18: shown, and in no other figure.</summary>
    public decimal NotIncomeAmount { get; private set; }

    public decimal ImputationCredits { get; private set; }

    public decimal ForeignTaxCredits { get; private set; }

    /// <summary>R20: every line is worked out.</summary>
    public bool Complete { get; private set; }

    public int IncompleteLines { get; private set; }

    public int ValuationRunId { get; private set; }

    public DateTimeOffset WorkedOutAt { get; private set; }

    public IReadOnlyList<FundIncomeLine> Lines => _lines;

    /// <summary>R18 to R20, R23: the income of the fund and the day of <paramref name="valuation"/> from its
    /// <paramref name="lines"/>, worked out by the run <paramref name="runId"/> at <paramref name="at"/>. The only way to build
    /// one.</summary>
    public static FundIncome From(FundValuation valuation, IReadOnlyCollection<FundIncomeLine> lines, int runId, DateTimeOffset at) => new();
}
