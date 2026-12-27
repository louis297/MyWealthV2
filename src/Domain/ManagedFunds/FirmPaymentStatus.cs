namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The state of the payment of the firm into the fund for a pricing error
/// (docs/features/fund-pricing-errors.md R33).</summary>
public enum FirmPaymentStatus
{
    /// <summary>The error is not applied yet, or the firm pays nothing.</summary>
    None = 0,

    AwaitingReceipt = 1,

    /// <summary>Its credit line arrived and its <c>TransferIn</c> is posted.</summary>
    Received = 2
}
