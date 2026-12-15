namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-records R5, due-diligence-entities R4: what a Customer is, on their due diligence record. No name is
/// reserved; another kind of holder has no value until a spec opens it.
/// </summary>
public enum HolderKind
{
    /// <summary>One person.</summary>
    Individual = 0,

    /// <summary>A company, incorporated in New Zealand or elsewhere.</summary>
    Company = 1,

    /// <summary>An express trust: the trust is the Customer, and not its trustees.</summary>
    Trust = 2
}
