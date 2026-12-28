namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Where the payment between a fund and Inland Revenue for a quarter is (docs/features/fund-tax.md R24, R29).</summary>
public enum FundTaxPaymentStatus
{
    /// <summary>Nothing to pay, or the quarter is not applied.</summary>
    None = 0,

    /// <summary>The fund owes Inland Revenue, or is owed by it.</summary>
    Due = 1,

    /// <summary>A person named the bank's line that paid it.</summary>
    Recorded = 2
}
