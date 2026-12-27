namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a person writes of a pricing error, beside its days (docs/features/fund-pricing-errors.md R9).</summary>
public sealed record PricingErrorTerms(string Cause, DateOnly FoundOn, string? NoticeText = null);

/// <summary>A deal of a day of a pricing error: the instruction, and the units its Account held just before the deal
/// (docs/features/fund-pricing-errors.md R14, R15).</summary>
public sealed record WorkedDeal(DealingInstruction Instruction, decimal HeldBefore);

/// <summary>
/// What a day of a pricing error is worked out from (docs/features/fund-pricing-errors.md R10 to R19): its published price, the
/// net asset value it should have had, the row of pricing settings of the day, the materiality threshold of that row, the
/// management fee of each day that carries its value, and the instructions dealt at its price.
/// </summary>
public sealed record WorkedDay(
    UnitPrice Price,
    decimal CorrectNetAssetValue,
    UnitPricingSettings Settings,
    decimal ThresholdPercent,
    IReadOnlyList<AccruedFee> Fees,
    IReadOnlyList<WorkedDeal> Deals)
{
    public DateOnly Date => Price.Date;

    /// <summary>R7: the figure the published price was worked out from.</summary>
    public decimal PricedNetAssetValue => 0m;

    /// <summary>R11: below 0 when the day was understated.</summary>
    public decimal Overstatement => 0m;

    public decimal CorrectPrice => 0m;

    /// <summary>R11: why the net asset value cannot be that of the day, or none.</summary>
    public string? Refusal(int moneyDecimals) => null;
}

/// <summary>What a pricing error is worked out from (docs/features/fund-pricing-errors.md R13): its days, and the least
/// compensation and the unit decimals of the settings of its last day (R4).</summary>
public sealed record PricingErrorWorking(
    IReadOnlyList<WorkedDay> Days, decimal MinimumCompensationAmount, int UnitDecimals, int MoneyDecimals);
