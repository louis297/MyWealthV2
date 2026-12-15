namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-records R7, due-diligence-entities R8: why a party is on a due diligence record. A record has
/// exactly one <see cref="Customer"/> party, the Customer itself; every other party is <see cref="Related"/>.</summary>
public enum PartyRole
{
    Customer = 0,

    /// <summary>A person or an entity behind the Customer or acting for it.</summary>
    Related = 1
}
