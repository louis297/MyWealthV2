namespace MyWealthV2.Domain.Tax;

/// <summary>Why a Customer has the rate they have for the income of a managed fund (docs/features/fund-tax.md R6).</summary>
public enum InvestorRateBasis
{
    /// <summary>The Customer told the firm the rate.</summary>
    Notified = 0,

    /// <summary>The Customer told the firm none.</summary>
    NotNotified = 1,

    /// <summary>The firm does not hold the Customer's IRD number.</summary>
    NoIrdNumber = 2,

    /// <summary>The Customer is not a tax resident of New Zealand.</summary>
    NonResident = 3
}
