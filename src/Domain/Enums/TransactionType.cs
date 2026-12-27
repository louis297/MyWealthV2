namespace MyWealthV2.Domain.Enums;

public enum TransactionType
{
    TransferIn = 0,
    TransferOut = 1,
    Interest = 2,
    CloseOut = 3,
    Opening = 4,
    Reversal = 5,
    Dividend = 6,
    Buy = 7,
    Sell = 8,
    OpeningHoldings = 9,
    StockIn = 10,
    StockOut = 11,
    Split = 12,
    Bonus = 13,
    Scrip = 14,
    InternalTransfer = 15,
    FxConversion = 16,
    Adjustment = 17,

    /// <summary>A standalone fee: one <c>Fee</c> cash leg and nothing else (advisory-fee-collection R10).</summary>
    Fee = 18,

    /// <summary>Units of a managed fund issued against money (fund-dealing R21).</summary>
    UnitIssue = 19,

    /// <summary>Units of a managed fund cancelled, against money unless they are worth nothing (fund-dealing R21).</summary>
    UnitCancellation = 20,

    /// <summary>Money for a former unit holder who got too little by a pricing error (fund-pricing-errors R28).</summary>
    UnitCompensation = 21
}
