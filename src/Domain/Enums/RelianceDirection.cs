namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-reliance R6: who relies on whom under a reliance arrangement. Fixed at the create.</summary>
public enum RelianceDirection
{
    /// <summary>The firm relies on the other firm, which does due diligence that the firm uses.</summary>
    Inward = 0,

    /// <summary>The other firm relies on the firm.</summary>
    Outward = 1
}
