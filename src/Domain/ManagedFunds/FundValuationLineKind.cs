namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a line of a fund valuation counts (docs/features/fund-valuation.md R8, R11; docs/features/fund-dealing.md
/// R32; docs/features/fund-charges.md R19).</summary>
public enum FundValuationLineKind
{
    Account = 0,
    DividendReceivable = 1,

    /// <summary>The money of applications that were dealt and has not reached the fund account; an asset.</summary>
    ApplicationsReceivable = 2,

    /// <summary>The money of redemptions that were dealt and has not left the fund account; a liability.</summary>
    RedemptionsPayable = 3,

    /// <summary>The management fee that accrued and has not left the fund account; a liability with no account.</summary>
    ManagementFeePayable = 4,

    /// <summary>What one fund expense accrued and has not left the fund account; a liability with no account.</summary>
    ExpensePayable = 5,

    /// <summary>What the firm owes the fund for a pricing error and has not reached the fund account; an asset
    /// (docs/features/fund-pricing-errors.md R34).</summary>
    CompensationReceivable = 6,

    /// <summary>What the fund owes former unit holders for a pricing error and has not left the fund account; a liability
    /// (docs/features/fund-pricing-errors.md R34).</summary>
    CompensationPayable = 7,

    /// <summary>What the fund owes Inland Revenue for the tax of a quarter and has not left the fund account; a liability
    /// (docs/features/fund-tax.md R27).</summary>
    TaxPayable = 8,

    /// <summary>What Inland Revenue owes the fund for the credits of a quarter and has not reached the fund account; an asset
    /// (docs/features/fund-tax.md R27).</summary>
    TaxReceivable = 9
}
