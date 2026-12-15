namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-entities R29: what a party holds in a submission that a verification may verify: the particulars of a
/// person or of an entity, and the authority of a party that acts on behalf. A person's particulars alone convert to it.
/// </summary>
public sealed record PartyParticulars(PersonParticulars? Person, EntityParticulars? Entity, string? Authority)
{
    public static implicit operator PartyParticulars(PersonParticulars person) => new(person, null, null);
}
