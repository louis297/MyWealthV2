namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-decision R18; due-diligence-enhanced R4, R5: the level of due diligence a submission is prepared at and
/// an approval keeps. <c>Simplified</c> is a reserved name that no write accepts.
/// </summary>
public enum DueDiligenceLevel
{
    Standard = 0,

    Enhanced = 1
}
