namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-evidence R23; due-diligence-enhanced R23: what a verification verifies, in the order a read
/// lists them.</summary>
public enum VerifiedParticular
{
    Name = 0,

    DateOfBirth = 1,

    /// <summary>The lines and the country of the party's address.</summary>
    Address = 2,

    /// <summary>The source of wealth of the relationship; on the Customer party only.</summary>
    SourceOfWealth = 3,

    /// <summary>The source of funds of the relationship; on the Customer party only.</summary>
    SourceOfFunds = 4,

    /// <summary>Due-diligence-entities R29: the legal form, the country, the day of formation and the structure of an
    /// entity.</summary>
    Structure = 5,

    /// <summary>Due-diligence-entities R29: the authority of a party that acts on behalf of the Customer.</summary>
    Authority = 6
}
