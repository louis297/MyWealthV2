namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The units and the money of a deal, as dealt or at the correct price (docs/features/fund-pricing-errors.md R15).</summary>
public readonly record struct DealFigures(decimal Units, decimal Money);

/// <summary>What an Account would have more, had a deal been at the correct price (docs/features/fund-pricing-errors.md R16).
/// Each is below 0 when the Account got more than that.</summary>
public readonly record struct DealDifference(decimal UnitsShort, decimal CashShort, decimal LossUnits, decimal Loss);

/// <summary>What an Account is owed, or gained, over its deals (docs/features/fund-pricing-errors.md R17, R18).
/// <see cref="Units"/> and <see cref="Amount"/> are set on a <see cref="CompensationPosition.Disadvantaged"/> line only.</summary>
public sealed record CompensationFigures(
    CompensationPosition Position, decimal LossUnits, decimal Loss, decimal? Units, decimal? Amount, bool BelowMinimum);

/// <summary>A day of the management fee as it was accrued (docs/features/fund-charges.md R16).</summary>
public readonly record struct AccruedFee(decimal RatePercent, decimal Amount);

/// <summary>The arithmetic of a pricing error: the correct price and its size, the difference of a deal, what an Account is
/// owed, the fee on value that was not there, what the firm pays, and the remedy (docs/features/fund-pricing-errors.md R11,
/// R16 to R20, R26). Reads no clock and no store.</summary>
public static class PricingErrorRules
{
    /// <summary>R11: the net asset value the day should have had, per unit.</summary>
    public static decimal CorrectPrice(decimal netAssetValue, decimal units, int decimals) =>
        UnitPriceRules.Price(netAssetValue, units, decimals);

    /// <summary>R11: the difference as a percentage of the correct price, to 2 decimals; above 0 when the published price was
    /// too high.</summary>
    public static decimal ErrorPercent(decimal published, decimal correct) => UnitPriceRules.MovePercent(published, correct);

    /// <summary>R11: whether the difference is at least <paramref name="thresholdPercent"/> of the correct price. Multiplies and
    /// never divides, so a difference of exactly the threshold reaches it.</summary>
    public static bool ReachesThreshold(decimal published, decimal correct, decimal thresholdPercent) =>
        Math.Abs(published - correct) * 100m >= thresholdPercent * correct;

    /// <summary>R16: what the deal <paramref name="dealt"/> would have given more at <paramref name="correctPrice"/>, where it
    /// is <paramref name="correct"/>.</summary>
    public static DealDifference Difference(
        DealingInstructionKind kind, DealFigures dealt, DealFigures correct, decimal correctPrice, int moneyDecimals)
    {
        // An application takes units for money, a redemption money for units.
        var (unitsShort, cashShort) = kind == DealingInstructionKind.Application
            ? (correct.Units - dealt.Units, dealt.Money - correct.Money)
            : (dealt.Units - correct.Units, correct.Money - dealt.Money);
        return new DealDifference(
            unitsShort,
            cashShort,
            unitsShort + cashShort / correctPrice,
            decimal.Round(unitsShort * correctPrice + cashShort, moneyDecimals, MidpointRounding.AwayFromZero));
    }

    /// <summary>R17, R18: the line of one Account over the <paramref name="deals"/> it has in the error.</summary>
    public static CompensationFigures Line(IReadOnlyCollection<DealDifference> deals, decimal minimum, int unitDecimals)
    {
        var loss = deals.Sum(deal => deal.Loss);
        var lossUnits = deals.Sum(deal => deal.LossUnits);
        if (loss <= 0m)
        {
            var position = loss < 0m ? CompensationPosition.Advantaged : CompensationPosition.Unaffected;
            return new CompensationFigures(position, lossUnits, loss, null, null, false);
        }

        // Over deals of several days the units can be 0 or less while money is owed.
        var units = Math.Max(0m, decimal.Round(lossUnits, unitDecimals, MidpointRounding.ToZero));
        return new CompensationFigures(CompensationPosition.Disadvantaged, lossUnits, loss, units, loss, loss < minimum);
    }

    /// <summary>R19: the days whose value is that of <paramref name="day"/>: itself, and each day after it before the next
    /// pricing day.</summary>
    public static IReadOnlyList<DateOnly> DaysCarried(DateOnly day, IReadOnlyCollection<UnitPricingSettings> settings)
    {
        var next = DealingRules.NextPricingDay(day, settings);
        return [.. Enumerable.Range(0, next.DayNumber - day.DayNumber).Select(day.AddDays)];
    }

    /// <summary>R19: the fee that the <paramref name="fees"/> of the days of an error have on <paramref name="overstatement"/>
    /// of value that was not there. A day that was understated has none.</summary>
    public static decimal ManagementFeeExcess(IEnumerable<AccruedFee> fees, decimal overstatement) =>
        overstatement <= 0m
            ? 0m
            : fees.Sum(fee => Math.Min(fee.Amount, FundChargeRules.ManagementFee(overstatement, fee.RatePercent)));

    /// <summary>R20: what the firm pays into the fund.</summary>
    public static decimal FirmPayment(decimal fundLoss, decimal managementFeeExcess, int moneyDecimals) =>
        decimal.Round(fundLoss + managementFeeExcess, moneyDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R26: how an Account that holds <paramref name="held"/> units now is put right; <paramref name="canPost"/>:
    /// whether money can be posted on it.</summary>
    public static CompensationRemedy Remedy(decimal held, decimal units, bool canPost) =>
        held > 0m && units > 0m ? CompensationRemedy.Units
        : canPost ? CompensationRemedy.Payment
        : CompensationRemedy.OutsidePlatform;
}
