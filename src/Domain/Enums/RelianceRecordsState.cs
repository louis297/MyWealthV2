namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-reliance R17: whether the firm asked the other firm for its verification records, and whether
/// they came. Worked out from the two days, not stored.</summary>
public enum RelianceRecordsState
{
    NotRequested = 0,

    Requested = 1,

    Received = 2
}
