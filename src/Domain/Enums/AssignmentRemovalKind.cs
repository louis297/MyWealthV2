namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-assignments R16: how an assignment of a portfolio ended.</summary>
public enum AssignmentRemovalKind
{
    /// <summary>A person took the portfolio off the account.</summary>
    Unassigned = 0,

    /// <summary>A person assigned another portfolio to the account.</summary>
    Replaced = 1,

    /// <summary>A person disabled the portfolio.</summary>
    PortfolioDisabled = 2
}
