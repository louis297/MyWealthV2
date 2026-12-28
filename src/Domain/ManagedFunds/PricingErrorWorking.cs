using System.Globalization;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a person writes of a pricing error, beside its days (docs/features/fund-pricing-errors.md R9).</summary>
public sealed record PricingErrorTerms(string Cause, DateOnly FoundOn, string? NoticeText = null);

/// <summary>A deal of a day of a pricing error, and the units its Account held just before it (docs/features/fund-pricing-errors.md R14,
/// R15): an instruction that was dealt, or the units that tax cancelled or issued (docs/features/fund-tax.md R33).</summary>
public sealed record WorkedDeal
{
    public WorkedDeal(DealingInstruction instruction, decimal heldBefore)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        (Instruction, HeldBefore) = (instruction, heldBefore);
    }

    /// <summary>Fund-tax R33: a line whose units were cancelled or issued; no other line is a deal.</summary>
    public WorkedDeal(FundTaxLine taxLine)
    {
        ArgumentNullException.ThrowIfNull(taxLine);
        if (taxLine is not { Outcome: FundTaxLineOutcome.UnitsCancelled or FundTaxLineOutcome.UnitsIssued, HeldBefore: { } held })
        {
            throw new DomainException("A tax line is a deal of a pricing error when units were cancelled or issued for it.");
        }

        (TaxLine, HeldBefore) = (taxLine, held);
    }

    public DealingInstruction? Instruction { get; }

    public FundTaxLine? TaxLine { get; }

    public decimal HeldBefore { get; }

    public int AccountId => Instruction?.AccountId ?? TaxLine!.AccountId;

    internal int TenantId => Instruction?.TenantId ?? TaxLine!.TenantId;

    /// <summary>The pricing day it was dealt on.</summary>
    internal DateOnly? Day => Instruction?.PricingDay ?? TaxLine!.FundTaxQuarter.AppliedDay;

    internal PricingErrorDealKind Kind => TaxLine?.Outcome switch
    {
        null => PricingErrorDealKind.Instruction,
        FundTaxLineOutcome.UnitsIssued => PricingErrorDealKind.TaxIssue,
        _ => PricingErrorDealKind.TaxCancellation
    };

    /// <summary>R16: which way the units went. A credit gives units, as an application does, and tax takes them, as a redemption
    /// does.</summary>
    internal DealingInstructionKind AsInstruction => Instruction?.Kind
        ?? (Kind == PricingErrorDealKind.TaxIssue ? DealingInstructionKind.Application : DealingInstructionKind.Redemption);

    /// <summary>What it moved. The money of a tax line is the size of its net tax, which no price changes.</summary>
    internal DealFigures Dealt => Instruction is { } instruction
        ? new DealFigures(instruction.Units!.Value, instruction.Amount!.Value)
        : new DealFigures(TaxLine!.Units!.Value, Math.Abs(TaxLine.NetTax));

    /// <summary>R15, fund-tax R33: what it would have moved at <paramref name="price"/>; nothing for an application that would have been
    /// rejected.</summary>
    internal DealFigures At(decimal price, UnitPricingSettings settings, int moneyDecimals)
    {
        if (Instruction is { } instruction)
        {
            return instruction.WorkOutAgain(price, settings, HeldBefore, moneyDecimals) is { } again
                ? new DealFigures(again.Units, again.Amount)
                : default;
        }

        var units = Kind == PricingErrorDealKind.TaxIssue
            ? FundTaxRules.UnitsToIssue(TaxLine!.NetTax, price, settings.UnitDecimals)
            : FundTaxRules.UnitsToCancel(TaxLine!.NetTax, price, settings.UnitDecimals, HeldBefore);
        return new DealFigures(units, Math.Abs(TaxLine.NetTax));
    }
}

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
    /// <summary>What the stored columns hold (§6): a percentage, a number of units, and the loss in units.</summary>
    private const decimal MaxPercent = 9_999_999.99m;
    private const decimal MaxUnits = 9_999_999_999m;
    private const decimal MaxLossUnits = 9_999_999_999_999_999m;

    public DateOnly Date => Price.Date;

    /// <summary>R7: the figure the published price was worked out from.</summary>
    public decimal PricedNetAssetValue => Price.PricedNetAssetValue;

    /// <summary>R11: below 0 when the day was understated.</summary>
    public decimal Overstatement => PricedNetAssetValue - CorrectNetAssetValue;

    public decimal CorrectPrice => PricingErrorRules.CorrectPrice(CorrectNetAssetValue, Price.UnitsOnIssue, Price.PriceDecimals);

    /// <summary>R11: why the net asset value cannot be that of the day, or none.</summary>
    public string? Refusal(int moneyDecimals)
    {
        if (CorrectNetAssetValue <= 0m || decimal.Round(CorrectNetAssetValue, moneyDecimals) != CorrectNetAssetValue)
        {
            return $"CorrectNetAssetValue must be above 0, with at most {moneyDecimals} decimal places.";
        }

        if (CorrectNetAssetValue > UnitPrice.MaxNetAssetValue)
        {
            return TooLarge;
        }

        var price = CorrectPrice;
        if (price <= 0m)
        {
            return $"This value gives {Date:yyyy-MM-dd} no price above 0.";
        }

        if (price == Price.Price)
        {
            return $"The correct price of {Date:yyyy-MM-dd} is the published price, "
                + $"{price.ToString($"F{Price.PriceDecimals}", CultureInfo.InvariantCulture)}.";
        }

        return price > UnitPrice.MaxPrice
            || Math.Abs(PricingErrorRules.ErrorPercent(Price.Price!.Value, price)) > MaxPercent
            || Deals.Any(deal => IsTooLarge(deal, price, moneyDecimals))
            ? TooLarge
            : null;
    }

    private string TooLarge => $"The figures of {Date:yyyy-MM-dd} at this value are too large to store. Check the value.";

    private bool IsTooLarge(WorkedDeal deal, decimal price, int moneyDecimals)
    {
        try
        {
            var (correct, difference) = PricingErrorDeal.Compare(deal, price, Settings, moneyDecimals);
            return correct.Units > MaxUnits || Math.Abs(difference.UnitsShort) > MaxUnits
                || correct.Money > UnitPrice.MaxNetAssetValue || Math.Abs(difference.CashShort) > UnitPrice.MaxNetAssetValue
                || Math.Abs(difference.Loss) > UnitPrice.MaxNetAssetValue || Math.Abs(difference.LossUnits) > MaxLossUnits;
        }
        catch (OverflowException)
        {
            return true;
        }
    }
}

/// <summary>What a pricing error is worked out from (docs/features/fund-pricing-errors.md R13): its days, and the least
/// compensation and the unit decimals of the settings of its last day (R4).</summary>
public sealed record PricingErrorWorking(
    IReadOnlyList<WorkedDay> Days, decimal MinimumCompensationAmount, int UnitDecimals, int MoneyDecimals);
