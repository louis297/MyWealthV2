namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why the payment of a dealing settlement failed (docs/features/fund-dealing.md R23, R26, R29).</summary>
public enum DealingSettlementFailure
{
    /// <summary>One side had no active bank account.</summary>
    NoBankAccount = 0,

    /// <summary>The bank refused the payment.</summary>
    PaymentRejected = 1,

    /// <summary>The payment was made and came back.</summary>
    PaymentReturned = 2
}
