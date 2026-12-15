namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-records R7, due-diligence-entities R8: what a party of a due diligence record is.</summary>
public enum PartyKind
{
    Person = 0,

    /// <summary>A company, a trust or another body that is not one person.</summary>
    Entity = 1
}
