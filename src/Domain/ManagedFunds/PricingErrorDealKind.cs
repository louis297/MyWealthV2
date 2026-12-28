namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What moved units at the price of a day of a pricing error (docs/features/fund-pricing-errors.md R14,
/// docs/features/fund-tax.md R33).</summary>
public enum PricingErrorDealKind
{
    /// <summary>A dealing instruction.</summary>
    Instruction = 0,

    /// <summary>Units cancelled for the tax of a quarter.</summary>
    TaxCancellation = 1,

    /// <summary>Units issued for a tax credit.</summary>
    TaxIssue = 2
}
