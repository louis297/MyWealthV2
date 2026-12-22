namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Portfolio-purpose R4: the part of one Instrument that is of one asset category, in whole percent. Built only by
/// <see cref="Instrument"/>, which passes its own <c>TenantId</c> down.
/// </summary>
public class InstrumentAssetCategory : BaseAuditableEntity
{
    private InstrumentAssetCategory()
    {
    }

    public int TenantId { get; private set; }

    public int InstrumentId { get; private set; }

    public AssetCategory Category { get; private set; }

    public int Percent { get; private set; }

    internal static InstrumentAssetCategory Create(int tenantId, AssetCategory category, int percent) =>
        new() { TenantId = tenantId, Category = category, Percent = percent };

    internal void Set(int percent) => Percent = percent;
}
