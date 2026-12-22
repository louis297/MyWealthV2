namespace MyWealthV2.Domain.Enums;

/// <summary>
/// Portfolio-purpose R28: whether a portfolio names a risk profile among its suited profiles. It says what the firm stated,
/// not that the portfolio is suitable for anyone (R34).
/// </summary>
public enum SuitedProfileMatch
{
    /// <summary>The portfolio has no suited profile that is on the firm's current list. Neither "suits" nor "does not suit".</summary>
    NotStated = 0,

    Named = 1,

    NotNamed = 2
}
