namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// How the income of a managed fund of one UTC day was shared among its unit holders (docs/features/fund-tax.md R9 to R12): the
/// units on issue at the end of the day before, the three figures of the fund income, and a line per Account that held units then.
/// In NZD. Never changed after it is stored.
/// </summary>
public class FundAttribution
{
    private readonly List<FundAttributionLine> _lines = [];

    private FundAttribution()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly Date { get; private set; }

    public int TaxYear { get; private set; }

    /// <summary>The income it shares.</summary>
    public long FundIncomeId { get; private set; }

    /// <summary>R10: at the end of the day before.</summary>
    public decimal UnitsOnIssue { get; private set; }

    public decimal TaxableAmount { get; private set; }

    public decimal ImputationCredits { get; private set; }

    public decimal ForeignTaxCredits { get; private set; }

    /// <summary>R11: the sum of the amounts of the lines.</summary>
    public decimal AttributedAmount { get; private set; }

    /// <summary>R11: what the rounding leaves, or the whole taxable amount when no unit was on issue. It is nobody's, and no tax is
    /// worked out on it.</summary>
    public decimal UnattributedAmount { get; private set; }

    /// <summary>R12: that of its income.</summary>
    public bool Complete { get; private set; }

    public int LineCount { get; private set; }

    public int ValuationRunId { get; private set; }

    public DateTimeOffset AttributedAt { get; private set; }

    public IReadOnlyList<FundAttributionLine> Lines => _lines;

    /// <summary>R10, R11: shares <paramref name="income"/> by the <paramref name="unitsByAccount"/> of the end of the day before.
    /// The only way to build one.</summary>
    public static FundAttribution From(
        FundIncome income, IReadOnlyDictionary<int, decimal> unitsByAccount, int runId, DateTimeOffset at) => new();
}
