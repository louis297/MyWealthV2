namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// One instruction that was dealt at the price of a day of a pricing error (docs/features/fund-pricing-errors.md R14 to R16):
/// what it moved, what it would have moved at the correct price, and the difference.
/// </summary>
public class PricingErrorDeal
{
    private PricingErrorDeal()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int PricingErrorId { get; private set; }

    public int PricingErrorDayId { get; private set; }

    public PricingErrorDay Day { get; private set; } = null!;

    public int DealingInstructionId { get; private set; }

    public int CompensationLineId { get; private set; }

    public PricingErrorCompensationLine CompensationLine { get; private set; } = null!;

    /// <summary>R15: the units of the Account just before the deal.</summary>
    public decimal HeldBefore { get; private set; }

    public decimal Units { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>R15: both 0 for an application that would have been rejected.</summary>
    public decimal CorrectUnits { get; private set; }

    public decimal CorrectAmount { get; private set; }

    public decimal UnitsShort { get; private set; }

    public decimal CashShort { get; private set; }

    public decimal LossUnits { get; private set; }

    /// <summary>R16: above 0 when the Account got too little.</summary>
    public decimal Loss { get; private set; }
}
