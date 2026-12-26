namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Where the money of a fund charge payment is (docs/features/fund-charges.md R26 to R29). Stored as an int.</summary>
public enum FundChargePaymentStatus
{
    /// <summary>The fund's account cannot pay it yet; it has no outgoing payment and reserves nothing.</summary>
    AwaitingCash = 0,

    /// <summary>An outgoing payment is open, and the amount is reserved on the fund account.</summary>
    AwaitingPayment = 1,

    PaymentFailed = 2,

    /// <summary>The debit line arrived and the <c>Fee</c> Transaction is posted. The firm bank account is not read.</summary>
    Paid = 3
}
