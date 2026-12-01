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
}
