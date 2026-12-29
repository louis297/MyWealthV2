namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The limits of one managed fund at the end of one UTC day (docs/features/fund-limits.md R8 to R12): a line per limit, and the counts of
/// the day. Stored once, when the day is dealt, and never changed.
/// </summary>
public class FundLimitCheck
{
    private readonly List<FundLimitCheckLine> _lines = [];

    private FundLimitCheck()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly Date { get; private set; }

    /// <summary>R12: at the end of the day.</summary>
    public decimal UnitsOnIssue { get; private set; }

    public int InvestorCount { get; private set; }

    /// <summary>With 4 decimals; <c>null</c> with no unit on issue.</summary>
    public decimal? LargestInvestorPercent { get; private set; }

    public int InvestorsAtFivePercent { get; private set; }

    /// <summary>What the fund held, in its base currency; <c>null</c> when no mix was worked out.</summary>
    public decimal? MixTotal { get; private set; }

    /// <summary>The share of what nobody categorised in it; <c>null</c> when no mix was worked out.</summary>
    public decimal? UnknownPercent { get; private set; }

    /// <summary>The target investment mix it read; none for a fund that had none.</summary>
    public int? FundTargetInvestmentMixId { get; private set; }

    /// <summary>Every line was checked.</summary>
    public bool Complete { get; private set; }

    public int ValuationRunId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<FundLimitCheckLine> Lines => _lines;
}

/// <summary>One limit of a fund on one day (docs/features/fund-limits.md R10, R11). Never changed after it is stored.</summary>
public class FundLimitCheckLine
{
    private FundLimitCheckLine()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public long FundLimitCheckId { get; private set; }

    public FundLimitKind Kind { get; private set; }

    /// <summary>Set for <see cref="FundLimitKind.MixRange"/> only.</summary>
    public AssetCategory? Category { get; private set; }

    /// <summary><c>null</c> when it was not checked.</summary>
    public decimal? Measured { get; private set; }

    public int? Min { get; private set; }

    public int? Max { get; private set; }

    public FundLimitStatus Status { get; private set; }

    public FundLimitReason? Reason { get; private set; }

    /// <summary>R16: the breach that a line outside its range opened or continued.</summary>
    public int? FundLimitBreachId { get; private set; }

    public FundLimitBreach? Breach { get; private set; }
}
