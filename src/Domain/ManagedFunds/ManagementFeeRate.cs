namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// A dated row of the management fee of one managed fund: a rate in percent a year from a day (docs/features/fund-charges.md
/// R4 to R6). It is always written before its first day and never changes from that day on, so no day is charged at a rate
/// that was written on that day or later.
/// </summary>
public class ManagementFeeRate : BaseAuditableEntity
{
    public const string RatePercentMessage = "RatePercent must be 0 or more and at most 100, with at most 4 decimal places.";
    public const string EffectiveFromMessage = "EffectiveFrom must be after today (UTC).";
    public const string SameDayMessage = "The fund already has a rate from that day.";

    private ManagementFeeRate()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    /// <summary>The first day of the rate.</summary>
    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>1 is 1% a year; 0 charges nothing.</summary>
    public decimal RatePercent { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R5: a rate of <paramref name="fund"/> from <paramref name="effectiveFrom"/>, a day after
    /// <paramref name="today"/>.</summary>
    public static ManagementFeeRate From(ManagedFund fund, DateOnly effectiveFrom, decimal ratePercent, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var rate = new ManagementFeeRate
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id
        };
        rate.Apply(effectiveFrom, ratePercent, today);
        return rate;
    }

    /// <summary>R5: replaces both fields of a pending row.</summary>
    public void Change(DateOnly effectiveFrom, decimal ratePercent, DateOnly today)
    {
        EnsurePending(today);
        Apply(effectiveFrom, ratePercent, today);
    }

    /// <summary>R5: its first day is on or before <paramref name="today"/>.</summary>
    public bool IsInEffect(DateOnly today) => EffectiveFrom <= today;

    /// <summary>R5: refuses the change and the delete of a row in effect.</summary>
    public void EnsurePending(DateOnly today)
    {
        if (IsInEffect(today))
        {
            throw new ManagementFeeRateInEffectException();
        }
    }

    /// <summary>R4: the rate of <paramref name="day"/> among the <paramref name="rows"/> of one fund; none before the first
    /// one.</summary>
    public static ManagementFeeRate? On(IEnumerable<ManagementFeeRate> rows, DateOnly day) =>
        rows.Where(row => row.EffectiveFrom <= day).MaxBy(row => row.EffectiveFrom);

    /// <summary>R4: 0 or more and at most 100, with at most 4 decimals.</summary>
    public static bool IsRate(decimal percent) => percent is >= 0m and <= 100m && decimal.Round(percent, 4) == percent;

    private void Apply(DateOnly effectiveFrom, decimal ratePercent, DateOnly today)
    {
        if (effectiveFrom <= today)
        {
            throw new DomainException(EffectiveFromMessage);
        }

        if (!IsRate(ratePercent))
        {
            throw new DomainException(RatePercentMessage);
        }

        EffectiveFrom = effectiveFrom;
        RatePercent = ratePercent;
    }
}
