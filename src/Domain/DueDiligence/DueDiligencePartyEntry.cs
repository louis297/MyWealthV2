namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-entities R40: one entry of the parties a write gives a record: the stored id of a party of the record
/// or none for a new one, its role, and its particulars as a person or as an entity.
/// </summary>
public sealed record DueDiligencePartyEntry(
    Guid? Id,
    PartyRole Role,
    PersonParticulars? Person,
    EntityParticulars? Entity);
