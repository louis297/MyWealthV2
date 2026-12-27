namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>How an Account that got too little is put right (docs/features/fund-pricing-errors.md R26).</summary>
public enum CompensationRemedy
{
    /// <summary>A current unit holder: the units it is short of, at no cost (R27).</summary>
    Units = 0,

    /// <summary>A former unit holder: money on the Account (R28).</summary>
    Payment = 1,

    /// <summary>Nothing can be posted on the Account: the firm pays the person by itself (R29).</summary>
    OutsidePlatform = 2
}
