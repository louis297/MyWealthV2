namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-entities R16: what a related party is in or to the Customer. The first four are those of a
/// trust, the last four those of a company.</summary>
public enum PartyPosition
{
    Trustee = 0,
    Settlor = 1,
    Protector = 2,
    Beneficiary = 3,
    Director = 4,
    Shareholder = 5,

    /// <summary>A director who acts on the directions or instructions of another person.</summary>
    NomineeDirector = 6,

    /// <summary>A shareholder who acts on the directions or instructions of another person.</summary>
    NomineeShareholder = 7
}
