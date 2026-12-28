namespace MyWealthV2.Domain.Enums;

/// <summary>
/// The kind of process that wrote a Transaction (transaction-source R2). Later flows add the next value in their own
/// spec and widen <c>CK_Transactions_SourceKind</c>.
/// </summary>
public enum TransactionSourceKind
{
    /// <summary>A person, through a create route or reverse (R4, R7).</summary>
    Manual = 0,

    /// <summary>The Development seeds: <c>TestSeed</c> and the Development smoke seed (R6).</summary>
    Seed = 1,

    /// <summary>A portfolio rebalance; the source id is the rebalance handle (R5).</summary>
    Rebalance = 2,

    /// <summary>The bank feed; the source id is the statement line's PublicId (deposit-matching R32).</summary>
    BankFeed = 3,

    /// <summary>A payment the bank made for a withdrawal; the source id is the withdrawal's PublicId (withdrawals R41).</summary>
    Payment = 4,

    /// <summary>The remainder write-off of an account closure; the source id is the closure's PublicId
    /// (account-closure R18, R24).</summary>
    AccountClosure = 5,

    /// <summary>An interest run; the source id is the run's PublicId (interest-run R23).</summary>
    InterestRun = 6,

    /// <summary>A corporate action's entitlement posting; the source id is the corporate action's PublicId
    /// (corporate-actions R26).</summary>
    CorporateAction = 7,

    /// <summary>A fill of an order, as the broker reported it; the source id is the order's PublicId (orders R32).</summary>
    OrderFill = 8,

    /// <summary>A migration batch's opening balance; the source id is the batch's PublicId (migration-batches R27).</summary>
    Migration = 9,

    /// <summary>An in-kind transfer's <c>StockIn</c> or <c>StockOut</c>; the source id is the transfer's PublicId
    /// (in-kind-transfers R37, R49).</summary>
    InKindTransfer = 10,

    /// <summary>An <c>Adjustment</c> posted by the approval of an adjustment request; the source id is the request's
    /// PublicId (adjustment-review R13).</summary>
    AdjustmentRequest = 11,

    /// <summary>A <c>Fee</c> Transaction that collects an advisory fee charge; the source id is the advisory fee run's
    /// PublicId (advisory-fee-collection R10).</summary>
    AdvisoryFeeRun = 12,

    /// <summary>The deal of an application or a redemption of units; the source id is the dealing instruction's PublicId
    /// (fund-dealing R21).</summary>
    DealingInstruction = 13,

    /// <summary>The money of a dealing settlement on the account of the fund; the source id is the settlement's PublicId
    /// (fund-dealing R27, R28).</summary>
    DealingSettlement = 14,

    /// <summary>A <c>Fee</c> Transaction that pays a fund charge; the source id is the fund charge payment's PublicId
    /// (fund-charges R30).</summary>
    FundChargePayment = 15,

    /// <summary>The units or the money of a compensation; the source id is the compensation line's PublicId
    /// (fund-pricing-errors R30).</summary>
    PricingErrorCompensation = 16,

    /// <summary>What the firm paid into a managed fund for a pricing error; the source id is the error's PublicId
    /// (fund-pricing-errors R33).</summary>
    PricingErrorPayment = 17,

    /// <summary>Units cancelled for the tax of a managed fund, or issued for a tax credit; the source id is the tax line's
    /// PublicId (fund-tax R23).</summary>
    FundTax = 18,

    /// <summary>What a managed fund paid Inland Revenue for a quarter, or was refunded; the source id is the fund tax quarter's
    /// PublicId (fund-tax R29).</summary>
    FundTaxPayment = 19
}
