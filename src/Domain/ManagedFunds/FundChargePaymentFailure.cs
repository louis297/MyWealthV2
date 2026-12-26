namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Why a fund charge payment is not paid (docs/features/fund-charges.md R26, R27, R29). Stored as an int.</summary>
public enum FundChargePaymentFailure
{
    /// <summary>The fund has no Open account or no active bank account in its base currency, or the firm has none.</summary>
    NoBankAccount = 0,

    PaymentRejected = 1,
    PaymentReturned = 2
}
