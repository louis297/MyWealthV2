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

    public PricingErrorDealKind Kind { get; private set; }

    /// <summary>The instruction of a deal of the kind <see cref="PricingErrorDealKind.Instruction"/>.</summary>
    public int? DealingInstructionId { get; private set; }

    /// <summary>Fund-tax R33: the tax line of a deal of the two other kinds.</summary>
    public int? FundTaxLineId { get; private set; }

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

    internal DealDifference Difference => new(UnitsShort, CashShort, LossUnits, Loss);

    internal static PricingErrorDeal From(PricingErrorDay day, WorkedDeal worked, UnitPricingSettings settings, int moneyDecimals)
    {
        if (worked.Instruction is not { } instruction)
        {
            return new PricingErrorDeal { TenantId = day.TenantId, Day = day };
        }

        if (instruction.TenantId != day.TenantId || instruction.PricingDay != day.Date)
        {
            throw new DomainException("A deal of a pricing error is an instruction that was dealt at the price of its day.");
        }

        var (correct, difference) = Compare(worked, day.CorrectPrice, settings, moneyDecimals);
        return new PricingErrorDeal
        {
            TenantId = day.TenantId,
            Day = day,
            DealingInstructionId = instruction.Id,
            HeldBefore = worked.HeldBefore,
            Units = instruction.Units!.Value,
            Amount = instruction.Amount!.Value,
            CorrectUnits = correct.Units,
            CorrectAmount = correct.Money,
            UnitsShort = difference.UnitsShort,
            CashShort = difference.CashShort,
            LossUnits = difference.LossUnits,
            Loss = difference.Loss
        };
    }

    /// <summary>R15, R16: the deal again at <paramref name="correctPrice"/>, and its difference.</summary>
    internal static (DealFigures Correct, DealDifference Difference) Compare(
        WorkedDeal worked, decimal correctPrice, UnitPricingSettings settings, int moneyDecimals)
    {
        if (worked.Instruction is not { } instruction)
        {
            return default;
        }

        var again = instruction.WorkOutAgain(correctPrice, settings, worked.HeldBefore, moneyDecimals);
        var correct = again is null ? default : new DealFigures(again.Units, again.Amount);
        var dealt = new DealFigures(instruction.Units!.Value, instruction.Amount!.Value);
        return (correct, PricingErrorRules.Difference(instruction.Kind, dealt, correct, correctPrice, moneyDecimals));
    }

    internal void Attach(PricingErrorCompensationLine line) => CompensationLine = line;
}
