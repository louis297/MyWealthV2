namespace MyWealthV2.Domain.Enums;

/// <summary>Account-monitoring R21 to R24: how a person closed an alert.</summary>
public enum AlertOutcome
{
    /// <summary>R22: what the firm knows of the Customer accounts for what the alert shows.</summary>
    Explained = 0,

    /// <summary>R23: it does not; the due diligence record is due for review.</summary>
    Unexplained = 1
}
