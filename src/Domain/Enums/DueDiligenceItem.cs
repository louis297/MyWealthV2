namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-records R18; due-diligence-enhanced R16; due-diligence-entities R23, R24: what a due diligence
/// record, or a party of it, may still be missing. The order of a read is that of R23 and R24, not that of the values.
/// The two sources are missing only at the enhanced level, for a source the firm examines.</summary>
public enum DueDiligenceItem
{
    FamilyName = 0,
    DateOfBirth = 1,
    Address = 2,
    Purpose = 3,
    SourceOfWealth = 4,
    SourceOfFunds = 5,
    LegalName = 6,
    LegalForm = 7,
    Country = 8,
    RegistrationNumber = 9,
    Structure = 10,
    Trustee = 11,
    BeneficialOwner = 12,
    Beneficiaries = 13,
    LoginHolder = 14,
    Circumstance = 15,
    RelatedParty = 16,
    Authority = 17
}
