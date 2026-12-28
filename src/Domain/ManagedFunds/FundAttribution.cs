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
        FundIncome income, IReadOnlyDictionary<int, decimal> unitsByAccount, int runId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(income);
        ArgumentNullException.ThrowIfNull(unitsByAccount);
        if (unitsByAccount.Values.Any(units => units < 0m))
        {
            throw new DomainException("An account cannot have fewer than 0 units at the end of a day.");
        }

        var unitsOnIssue = unitsByAccount.Values.Sum();
        var attribution = new FundAttribution
        {
            TenantId = income.TenantId,
            ManagedFundId = income.ManagedFundId,
            Date = income.Date,
            TaxYear = income.TaxYear,
            FundIncomeId = income.Id,
            UnitsOnIssue = unitsOnIssue,
            TaxableAmount = income.TaxableAmount,
            ImputationCredits = income.ImputationCredits,
            ForeignTaxCredits = income.ForeignTaxCredits,
            Complete = income.Complete,
            ValuationRunId = runId,
            AttributedAt = at
        };
        attribution._lines.AddRange(unitsByAccount
            .Where(account => account.Value > 0m)
            .OrderBy(account => account.Key)
            .Select(account => FundAttributionLine.Of(income, account.Key, account.Value, unitsOnIssue)));
        attribution.LineCount = attribution._lines.Count;
        attribution.AttributedAmount = attribution._lines.Sum(line => line.Amount);
        attribution.UnattributedAmount = attribution.TaxableAmount - attribution.AttributedAmount;
        return attribution;
    }
}
