namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R7, due-diligence-entities R8: a person or an entity a due diligence record is about, with a role. Its PublicId is the <c>id</c> of
/// the staff read, so that evidence can be attached to it later. Not an outside party of ADR 0021.
/// </summary>
public class DueDiligenceParty : BaseAuditableEntity
{
    private DueDiligenceParty()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public PartyKind Kind { get; private set; }

    public PartyRole Role { get; private set; }

    /// <summary>Due-diligence-entities R6: the Customer party takes the kind a new kind of holder gives it.</summary>
    internal void ChangeKind(PartyKind kind) => Kind = kind;

    internal static DueDiligenceParty Create(int tenantId, PartyKind kind, PartyRole role, Guid? publicId) =>
        new() { TenantId = tenantId, Kind = kind, Role = role, PublicId = publicId ?? Guid.NewGuid() };
}
