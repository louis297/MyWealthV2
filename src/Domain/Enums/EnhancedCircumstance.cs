namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Due-diligence-enhanced R7: a circumstance of the law that a person says is present when the enhanced level applies.
/// <c>Trust</c> and <c>NomineeArrangement</c> are reserved names that no write accepts (KY8), so they have no value here.
/// </summary>
public enum EnhancedCircumstance
{
    /// <summary>A non-resident Customer from a country with insufficient anti-money laundering systems (the Act,
    /// section 22(1)(a)(ii)).</summary>
    HighRiskCountry = 0,

    /// <summary>The firm has determined that the Customer is a politically exposed person (section 22(2)).</summary>
    PoliticallyExposedPerson = 1,

    /// <summary>A complex or unusually large transaction, or an unusual pattern (section 22(1)(c)).</summary>
    UnusualTransactions = 2,

    /// <summary>The firm considers that the level of risk is such that enhanced due diligence should apply
    /// (section 22(1)(d)).</summary>
    AssessedRisk = 3
}
