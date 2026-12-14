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
    HighRiskRating = 2,

    /// <summary>Due-diligence-screening R38: a party of the current submission has a hit of the kind
    /// PoliticallyExposedPerson that is a match. Read only by a holder of <c>due-diligence.screen</c>.</summary>
    PoliticallyExposedPersonMatch = 3,

    /// <summary>Due-diligence-screening R38: the same for the kind Sanctions.</summary>
    SanctionsMatch = 4
}
