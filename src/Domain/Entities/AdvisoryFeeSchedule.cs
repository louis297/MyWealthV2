using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A tenant's advisory fee schedule for one Account currency from <see cref="EffectiveFrom"/>
/// (advisory-fee-accrual R2–R7): marginal bands of annual rates. A row in effect never changes.
/// </summary>
public class AdvisoryFeeSchedule : BaseAuditableEntity
{
    /// <summary>R14: Actual/365 Fixed for every currency and year.</summary>
    public const int DaysInYear = 365;

    /// <summary>R14: a daily accrual is kept to 8 decimals.</summary>
    public const int AccrualDecimalPlaces = 8;

    private readonly List<AdvisoryFeeBand> _bands = [];

    private AdvisoryFeeSchedule()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public DateOnly EffectiveFrom { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<AdvisoryFeeBand> BandRows => _bands;

    /// <summary>The bands in ascending order.</summary>
    public IReadOnlyList<FeeBand> Bands =>
        _bands.OrderBy(band => band.FromAmount).Select(band => new FeeBand(band.FromAmount, band.RatePercent)).ToList();

    public static AdvisoryFeeSchedule Create(
        int tenantId,
        Currency currency,
        DateOnly effectiveFrom,
        IReadOnlyList<FeeBand> bands,
        DateOnly today,
        Guid? publicId = null)
    {
        if (currency is null || string.IsNullOrWhiteSpace(currency.Code))
        {
            throw new DomainException("Currency is required.");
        }

        var schedule = new AdvisoryFeeSchedule
        {
            TenantId = tenantId,
            Currency = currency.Code.Trim().ToUpperInvariant(),
            PublicId = publicId ?? Guid.NewGuid()
        };
        schedule.Apply(effectiveFrom, bands, currency.DecimalPlaces, today);
        return schedule;
    }

    /// <summary>R5: a row is in effect from its first day on; before that it is pending.</summary>
    public bool IsInEffect(DateOnly today) => EffectiveFrom <= today;

    /// <summary>R6: replaces the date and the whole band set of a pending row. <c>Currency</c> is immutable.</summary>
    public void Update(DateOnly effectiveFrom, IReadOnlyList<FeeBand> bands, int decimalPlaces, DateOnly today)
    {
        EnsureDeletable(today);
        Apply(effectiveFrom, bands, decimalPlaces, today);
    }

    /// <summary>R6: refuses to change or delete a row in effect.</summary>
    public void EnsureDeletable(DateOnly today)
    {
        if (IsInEffect(today))
        {
            throw new AdvisoryFeeScheduleInEffectException();
        }
    }

    /// <summary>R14, R16: the fee one day's total earns, and the effective annual rate.</summary>
    public DailyAdvisoryFee AccrualFor(decimal total) => Accrue(FeeBands.Create(Bands, FeeBands.RateDecimalPlaces), total);

    /// <summary>R12: what <paramref name="bands"/> charge on <paramref name="value"/>, with the calculation of an
    /// accrual.</summary>
    public static AdvisoryFeePreview Preview(FeeBands bands, decimal value)
    {
        ArgumentNullException.ThrowIfNull(bands);
        var slices = bands.Slices(value);
        var day = Accrue(bands, value);
        return new AdvisoryFeePreview(value, slices, slices.Sum(slice => slice.Fee), day.EffectiveRatePercent, day.Amount);
    }

    /// <summary>R14: <c>Round(bands.Apply(total) / 365, 8, AwayFromZero)</c>; R16: the effective rate to 4 decimals.</summary>
    private static DailyAdvisoryFee Accrue(FeeBands bands, decimal total)
    {
        if (total <= 0m)
        {
            return new DailyAdvisoryFee(0m, 0m);
        }

        var yearly = bands.Apply(total);
        var amount = decimal.Round(yearly / DaysInYear, AccrualDecimalPlaces, MidpointRounding.AwayFromZero);
        var rate = decimal.Round(yearly / total * 100m, FeeBands.RateDecimalPlaces, MidpointRounding.AwayFromZero);
        return new DailyAdvisoryFee(amount, rate);
    }

    private void Apply(DateOnly effectiveFrom, IReadOnlyList<FeeBand> bands, int decimalPlaces, DateOnly today)
    {
        if (effectiveFrom <= today)
        {
            throw new DomainException("EffectiveFrom must be after today.");
        }

        var shape = FeeBands.Create(bands, decimalPlaces);
        EffectiveFrom = effectiveFrom;
        _bands.Clear();
        _bands.AddRange(shape.Items.Select(band => AdvisoryFeeBand.Create(TenantId, band.From, band.RatePercent)));
    }
}
