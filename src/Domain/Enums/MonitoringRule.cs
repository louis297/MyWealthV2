namespace MyWealthV2.Domain.Enums;

/// <summary>Account-monitoring §4.3: the rule of an alert. The monitoring check writes the first five; a person writes
/// the sixth.</summary>
public enum MonitoringRule
{
    /// <summary>R10: the payer of a deposit does not hold the Customer's name.</summary>
    PayerName = 0,

    /// <summary>R11: the deposits of 365 days pass a share of the expected deposits.</summary>
    ExpectedDeposits = 1,

    /// <summary>R12: money comes in and goes out within days.</summary>
    InAndOut = 2,

    /// <summary>R13: a withdrawal to a nominated bank account verified days ago.</summary>
    NewPayee = 3,

    /// <summary>R14: an in-kind transfer that changes the beneficial owner.</summary>
    OwnerChange = 4,

    /// <summary>R15: a person of the firm wrote down what they saw.</summary>
    RaisedByPerson = 5
}
