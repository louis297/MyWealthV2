namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Where the money of a dealing settlement is (docs/features/fund-dealing.md R24 to R29).</summary>
public enum DealingSettlementStatus
{
    /// <summary>The fund's account cannot pay it yet; it has no payment. Redemptions only.</summary>
    AwaitingCash = 0,

    /// <summary>A payment is open.</summary>
    AwaitingPayment = 1,

    /// <summary>Paid by one bank account and not yet received by the other.</summary>
    AwaitingReceipt = 2,

    PaymentFailed = 3,

    /// <summary>Paid and received.</summary>
    Completed = 4
}
