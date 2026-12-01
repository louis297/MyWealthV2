using MyWealthV2.Domain.AdvisoryFees;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// A tenant's advisory fee schedule for one Account currency from <see cref="EffectiveFrom"/>
/// (advisory-fee-accrual R2–R7): marginal bands of annual rates. A row in effect never changes.
/// </summary>
public class AdvisoryFeeSchedule : BaseAuditableEntity
{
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
    public IReadOnlyList<FeeBand> Bands => throw new NotImplementedException();

    public static AdvisoryFeeSchedule Create(
        int tenantId,
        Currency currency,
        DateOnly effectiveFrom,
        IReadOnlyList<FeeBand> bands,
        DateOnly today,
        Guid? publicId = null) => throw new NotImplementedException();

    public bool IsInEffect(DateOnly today) => throw new NotImplementedException();

    public void Update(DateOnly effectiveFrom, IReadOnlyList<FeeBand> bands, int decimalPlaces, DateOnly today) =>
        throw new NotImplementedException();

    public void EnsureDeletable(DateOnly today) => throw new NotImplementedException();

    public DailyAdvisoryFee AccrualFor(decimal total) => throw new NotImplementedException();

    public static AdvisoryFeePreview Preview(FeeBands bands, decimal value) => throw new NotImplementedException();
}
