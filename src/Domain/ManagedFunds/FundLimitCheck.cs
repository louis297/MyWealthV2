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

    /// <summary>The ranges by asset category, then the number of investors, then the share of the largest.</summary>
    public IReadOnlyList<FundLimitCheckLine> Lines => _lines;

    /// <summary>
    /// R9 to R12: the check of the day of <paramref name="valuation"/>, stored by the run <paramref name="runId"/> at
    /// <paramref name="at"/>. <paramref name="mix"/> is what the fund held that day; it is read only when <paramref name="target"/>, the
    /// target investment mix of the day, has a limit and the valuation is complete, and may be left out otherwise.
    /// <paramref name="taxed"/>: the fund was a multi-rate PIE on the day.
    /// </summary>
    public static FundLimitCheck Of(
        ManagedFund fund, FundValuation valuation, FundTargetInvestmentMix? target, FundAssetMix? mix, FundInvestorCount investors, bool taxed,
        int runId, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(fund);
        ArgumentNullException.ThrowIfNull(valuation);
        ArgumentNullException.ThrowIfNull(investors);
        if (valuation.TenantId != fund.TenantId || valuation.ManagedFundId != fund.Id
            || (target is not null && (target.TenantId != fund.TenantId || target.ManagedFundId != fund.Id)))
        {
            throw new DomainException("The limits of a managed fund are checked on its own fund valuation and its own target mix.");
        }

        var limits = target?.Limits ?? [];
        var held = limits.Count == 0 || !valuation.Complete
            ? null
            : mix ?? throw new DomainException("A range of a managed fund is checked against what the fund held.");
        var check = new FundLimitCheck
        {
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            Date = valuation.Date,
            UnitsOnIssue = investors.UnitsOnIssue,
            InvestorCount = investors.Count,
            LargestInvestorPercent = investors.LargestPercent,
            InvestorsAtFivePercent = investors.Large.Count,
            MixTotal = held?.Total,
            UnknownPercent = held?.PercentOf(FundAssetCategory.Unknown),
            FundTargetInvestmentMixId = target?.Id,
            ValuationRunId = runId,
            CreatedAt = at
        };
        check._lines.AddRange(limits.Select(limit => FundLimitCheckLine.OfMix(fund.TenantId, limit.Category, limit.Range!, held)));
        if (taxed)
        {
            check._lines.Add(FundLimitCheckLine.OfInvestorNumber(fund.TenantId, investors));
            check._lines.Add(FundLimitCheckLine.OfLargestInvestor(fund.TenantId, investors));
        }

        check.Complete = check._lines.TrueForAll(line => line.Status != FundLimitStatus.NotChecked);
        return check;
    }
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

    public FundLimitGroup Group => Kind == FundLimitKind.MixRange ? FundLimitGroup.InvestmentPolicy : FundLimitGroup.PieRequirement;

    /// <summary>R16: how far the measure is from the range of the day; 0 inside it.</summary>
    internal decimal Distance => Measured is not { } measured ? 0m : measured < Min ? Min.Value - measured : measured > Max ? measured - Max.Value : 0m;

    /// <summary>R15: the fund, the kind and the category are the key of a limit.</summary>
    internal (FundLimitKind Kind, AssetCategory? Category) Key => (Kind, Category);

    /// <summary>R16: the breach that this line, which is outside its range, opened or continued.</summary>
    internal void Name(FundLimitBreach breach) => Breach = breach;

    /// <summary>R10: <paramref name="held"/> is <c>null</c> when the fund valuation of the day left something out.</summary>
    internal static FundLimitCheckLine OfMix(int tenantId, AssetCategory category, MixLimitRange range, FundAssetMix? held)
    {
        var measured = held?.PercentOf((FundAssetCategory)category);
        return new FundLimitCheckLine
        {
            TenantId = tenantId,
            Kind = FundLimitKind.MixRange,
            Category = category,
            Measured = measured,
            Min = range.Min,
            Max = range.Max,
            Status = measured is null ? FundLimitStatus.NotChecked : Of(measured >= range.Min && measured <= range.Max),
            Reason = measured is not null ? null : held is null ? FundLimitReason.ValuationIncomplete : FundLimitReason.NoAssets
        };
    }

    /// <summary>R11: checked also with no unit on issue, when it reads 0.</summary>
    internal static FundLimitCheckLine OfInvestorNumber(int tenantId, FundInvestorCount investors) => new()
    {
        TenantId = tenantId,
        Kind = FundLimitKind.MinimumInvestors,
        Measured = investors.Count,
        Min = PieRequirements.MinimumInvestors,
        Status = Of(investors.Count >= PieRequirements.MinimumInvestors)
    };

    /// <summary>R11: compared without rounding, so a line can read 20.0000 and be outside.</summary>
    internal static FundLimitCheckLine OfLargestInvestor(int tenantId, FundInvestorCount investors) => new()
    {
        TenantId = tenantId,
        Kind = FundLimitKind.MaximumInvestorInterest,
        Measured = investors.LargestPercent,
        Max = PieRequirements.MaximumInvestorInterestPercent,
        Status = investors.LargestPercent is null ? FundLimitStatus.NotChecked : Of(!investors.LargestIsAboveMaximum),
        Reason = investors.LargestPercent is null ? FundLimitReason.NoUnits : null
    };

    private static FundLimitStatus Of(bool inside) => inside ? FundLimitStatus.Inside : FundLimitStatus.Outside;
}
