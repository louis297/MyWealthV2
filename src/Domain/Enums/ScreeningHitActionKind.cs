namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-screening R30, R31: what was done to a hit.</summary>
public enum ScreeningHitActionKind
{
    Matched = 0,
    Dismissed = 1,
    Confirmed = 2,
    Reopened = 3
}
