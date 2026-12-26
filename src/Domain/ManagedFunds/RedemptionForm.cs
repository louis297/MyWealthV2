namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a redemption asks for (docs/features/fund-dealing.md R10).</summary>
public enum RedemptionForm
{
    /// <summary>A number of units.</summary>
    Units = 0,

    /// <summary>An amount of money in the base currency of the fund.</summary>
    Amount = 1,

    /// <summary>Every unit the account holds when it is dealt.</summary>
    All = 2
}
