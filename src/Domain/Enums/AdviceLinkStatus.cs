namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-assignments R10: what an advice link says of an assignment. It says what a person named, not that the
/// assignment is right.</summary>
public enum AdviceLinkStatus
{
    /// <summary>Nobody named a recommendation, or the last line is a note alone.</summary>
    NoAdvice = 0,

    /// <summary>The recommendation names the portfolio of the assignment.</summary>
    Follows = 1,

    /// <summary>The recommendation names another portfolio, or says to remove the one the account follows.</summary>
    Differs = 2,

    /// <summary>The record of the recommendation is withdrawn, or a later record replaces it.</summary>
    NotInForce = 3
}
