namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-reliance R5, R10, R11: whether a reliance arrangement is in force or has ended. Worked out
/// from its end, not stored.</summary>
public enum RelianceArrangementStatus
{
    InForce = 0,

    Ended = 1
}
