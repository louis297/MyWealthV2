namespace MyWealthV2.Domain.Enums;

/// <summary>How a statement line was matched: by its deposit reference, by a TenantAdmin (deposit-matching R17, R26),
/// as the payout of a withdrawal, or as a returned payout (withdrawals R40, R42), or as a recall (bank-returns R3).</summary>
public enum StatementLineMatchMethod
{
    Reference = 0,
    Manual = 1,
    Payment = 2,
    PaymentReturn = 3,

    /// <summary>The debit line of a recall or dishonour of a receipt (bank-returns R3).</summary>
    Recall = 4,

    /// <summary>The cash of a trade settlement, paid or received (trade-settlement R18, R19).</summary>
    Settlement = 5,

    /// <summary>A TenantAdmin matched a receipt to a migration batch as its funding (migration-batches R13).</summary>
    Migration = 6,

    /// <summary>The custodian's payment of a dividend for the firm's whole position (dividends R24, R26).</summary>
    Dividend = 7,

    /// <summary>The bank's interest on a fund bank account, posted as the income of the fund (managed-funds R23).</summary>
    Interest = 8,

    /// <summary>The money of a dealing settlement, paid or received by a bank account of the Customers or of a managed fund
    /// (fund-dealing R27, R28).</summary>
    DealingSettlement = 9,

    /// <summary>A fund charge that a bank account of a managed fund paid to the firm (fund-charges R28).</summary>
    FundCharge = 10,

    /// <summary>What the firm paid into a fund bank account for a pricing error (fund-pricing-errors R33).</summary>
    PricingErrorPayment = 11,

    /// <summary>The tax of a managed fund that the firm paid to Inland Revenue from a fund bank account, or that came back into it
    /// (fund-tax R29).</summary>
    FundTaxPayment = 12
}
