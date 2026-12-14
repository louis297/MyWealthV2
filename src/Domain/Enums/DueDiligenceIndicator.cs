namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-enhanced R13: a fact the platform holds about a Customer that a firm looks at when it chooses the level
/// of due diligence, in the order a read lists them. An indicator informs and refuses nothing (R14).
/// </summary>
public enum DueDiligenceIndicator
{
    /// <summary>The address of the Customer party in the current submission has a country other than NZ.</summary>
    AddressOverseas = 0,

    /// <summary>The Customer's tax profile says Overseas.</summary>
    TaxResidencyOverseas = 1,

    /// <summary>The approved submission carries a risk rating of the band High. Read only by a holder of
    /// <c>due-diligence.approve</c> (R15).</summary>
    HighRiskRating = 2
}
