namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-records R18; due-diligence-enhanced R16: what a due diligence record may still be missing, in
/// the order a read lists them. The two sources are missing only at the enhanced level, for a source the firm
/// examines.</summary>
public enum DueDiligenceItem
{
    FamilyName = 0,
    DateOfBirth = 1,
    Address = 2,
    Purpose = 3,
    SourceOfWealth = 4,
    SourceOfFunds = 5
}
