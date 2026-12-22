namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R11: what a recommendation says to do with the portfolio of an account.</summary>
public enum AdviceAction
{
    /// <summary>Assign the portfolio to an account that follows none, or to a new account.</summary>
    Assign = 0,

    /// <summary>Keep the portfolio the account follows.</summary>
    Keep = 1,

    /// <summary>Assign the portfolio in the place of the one the account follows.</summary>
    Change = 2,

    /// <summary>Take the portfolio off the account.</summary>
    Remove = 3
}
