namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A dated row of what a firm states that a managed fund aims to hold (docs/features/fund-update.md R7, R8): a whole percentage per
/// asset category, adding up to 100. The first row has no <see cref="EffectiveFrom"/> and holds from the fund's first day. A row in
/// effect never changes.
/// </summary>
public class FundTargetInvestmentMix : BaseEntity
{
    public const string RowsMessage =
        "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";
    public const string RangeMessage =
        "A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.";
    public const string EffectiveFromMessage = "EffectiveFrom must be after today (UTC).";
    public const string FirstRowMessage = "The first target mix of a fund holds from its first day and takes no EffectiveFrom.";

    private readonly List<FundTargetInvestmentMixRow> _rows = [];

    private FundTargetInvestmentMix()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The first day of the row; <c>null</c> on the first row of the fund.</summary>
    public DateOnly? EffectiveFrom { get; private set; }

    public int CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>In the order of the asset categories.</summary>
    public IReadOnlyList<FundTargetInvestmentMixRow> Rows => _rows;

    /// <summary>R7: the first row of a fund, which holds from its first day.</summary>
    public static FundTargetInvestmentMix First(ManagedFund fund, IReadOnlyList<TargetMixRowInput> rows, int byUserId, DateTimeOffset now) =>
        New(fund, null, rows, byUserId, now);

    /// <summary>R8: a row from <paramref name="effectiveFrom"/>, a day after <paramref name="today"/>.</summary>
    public static FundTargetInvestmentMix From(
        ManagedFund fund, DateOnly effectiveFrom, IReadOnlyList<TargetMixRowInput> rows, int byUserId, DateOnly today, DateTimeOffset now)
    {
        EnsureAfterToday(effectiveFrom, today);
        return New(fund, effectiveFrom, rows, byUserId, now);
    }

    /// <summary>Fund-limits R5: the rows that have a range, in the order of the asset categories.</summary>
    public IReadOnlyList<FundTargetInvestmentMixRow> Limits => [.. _rows.Where(row => row.Range is not null).OrderBy(row => row.Category)];

    /// <summary>R7, and fund-limits R5: why <paramref name="rows"/> are no target mix; <c>null</c> when they are one.</summary>
    public static string? Refusal(IReadOnlyList<TargetMixRowInput> rows) =>
        !rows.All(HasRangeOrNone) ? RangeMessage
        : rows.Count > 0
            && rows.All(row => Enum.IsDefined(row.Category) && IsWholePercentage(row.Percent))
            && rows.DistinctBy(row => row.Category).Count() == rows.Count
            && rows.Sum(row => row.Percent) == 100m ? null
        : RowsMessage;

    /// <summary>Both ends around the percentage, or neither beside a percentage that is not 0.</summary>
    private static bool HasRangeOrNone(TargetMixRowInput row) => row switch
    {
        { Min: null, Max: null } => row.Percent != 0m,
        { Min: { } min, Max: { } max } => IsWholePercentage(min) && IsWholePercentage(max) && min <= row.Percent && row.Percent <= max,
        _ => false
    };

    private static bool IsWholePercentage(decimal value) => value is >= 0m and <= 100m && value == decimal.Truncate(value);

    /// <summary>R8: the first row, or one whose first day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => EffectiveFrom is not { } from || from <= today;

    /// <summary>R8: refuses the change and the delete of a row in effect.</summary>
    public void EnsurePending(DateOnly today)
    {
        if (IsInEffect(today))
        {
            throw new TargetInvestmentMixInEffectException();
        }
    }

    /// <summary>R8: replaces the whole of a pending row.</summary>
    public void Change(DateOnly effectiveFrom, IReadOnlyList<TargetMixRowInput> rows, DateOnly today)
    {
        EnsurePending(today);
        EnsureAfterToday(effectiveFrom, today);
        Set(rows);
        EffectiveFrom = effectiveFrom;
    }

    /// <summary>R7: the target mix of <paramref name="day"/> among the <paramref name="rows"/> of one fund; none for a fund with no
    /// row.</summary>
    public static FundTargetInvestmentMix? On(IEnumerable<FundTargetInvestmentMix> rows, DateOnly day) =>
        rows.Where(row => row.IsInEffect(day)).MaxBy(row => row.EffectiveFrom ?? DateOnly.MinValue);

    private static FundTargetInvestmentMix New(
        ManagedFund fund, DateOnly? effectiveFrom, IReadOnlyList<TargetMixRowInput> rows, int byUserId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var mix = new FundTargetInvestmentMix
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            EffectiveFrom = effectiveFrom,
            CreatedByUserId = byUserId,
            CreatedAt = now
        };
        mix.Set(rows);
        return mix;
    }

    /// <summary>A category that stays keeps its row.</summary>
    private void Set(IReadOnlyList<TargetMixRowInput> rows)
    {
        if (Refusal(rows) is { } refusal)
        {
            throw new DomainException(refusal);
        }

        _rows.RemoveAll(existing => rows.All(row => row.Category != existing.Category));
        foreach (var row in rows)
        {
            var existing = _rows.Find(part => part.Category == row.Category);
            if (existing is null)
            {
                _rows.Add(existing = FundTargetInvestmentMixRow.Of(TenantId, row.Category));
            }

            existing.Set(row);
        }

        _rows.Sort((left, right) => left.Category.CompareTo(right.Category));
    }

    private static void EnsureAfterToday(DateOnly effectiveFrom, DateOnly today)
    {
        if (effectiveFrom <= today)
        {
            throw new DomainException(EffectiveFromMessage);
        }
    }
}

/// <summary>The part of a target investment mix in one asset category (R7).</summary>
public class FundTargetInvestmentMixRow : BaseEntity
{
    private FundTargetInvestmentMixRow()
    {
    }

    public int TenantId { get; private set; }

    public int FundTargetInvestmentMixId { get; private set; }

    public AssetCategory Category { get; private set; }

    public int Percent { get; private set; }

    /// <summary>Fund-limits R5: with <see cref="Max"/>, the range that makes the row a limit; both <c>null</c> on a row with none.</summary>
    public int? Min { get; private set; }

    public int? Max { get; private set; }

    /// <summary>Fund-limits R5: the range; <c>null</c> on a row with none.</summary>
    public MixLimitRange? Range => Min is { } min && Max is { } max ? new MixLimitRange(min, max) : null;

    internal static FundTargetInvestmentMixRow Of(int tenantId, AssetCategory category) => new() { TenantId = tenantId, Category = category };

    internal void Set(TargetMixRowInput input) => (Percent, Min, Max) = ((int)input.Percent, (int?)input.Min, (int?)input.Max);
}
