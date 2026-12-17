namespace MyWealthV2.Domain.Enums;

/// <summary>Due-diligence-review §4.3: why an approved due diligence record should be looked at again. The check writes
/// the first six; a person writes the seventh; the closing of an alert of account monitoring writes the eighth.</summary>
public enum ReviewReasonKind
{
    /// <summary>R10: the day the firm set for the next review has come.</summary>
    ScheduledReview = 0,

    /// <summary>R11: the tax residency is not the one the approval was shown.</summary>
    TaxResidencyChanged = 1,

    /// <summary>R12: a nominated bank account whose name does not hold the Customer's family name.</summary>
    BankAccountName = 2,

    /// <summary>R13: a hit marked as a match after the approval.</summary>
    ScreeningMatch = 3,

    /// <summary>R14: a verification the approval rests on was withdrawn.</summary>
    EvidenceWithdrawn = 4,

    /// <summary>R15: the rating the approval kept is no longer on the Tenant's list.</summary>
    RiskRatingNotOnList = 5,

    /// <summary>R16: a person says so, with a note.</summary>
    RaisedByPerson = 6,

    /// <summary>R16a; account-monitoring R23: a person closed an alert as not explained.</summary>
    MonitoringAlert = 7,

    /// <summary>R16b; due-diligence-reliance R21: the arrangement of a verification by reliance that the approval rests
    /// on has ended, and its verification records never came.</summary>
    RelianceEnded = 8
}
