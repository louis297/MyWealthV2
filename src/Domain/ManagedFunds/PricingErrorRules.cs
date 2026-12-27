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
    public static decimal CorrectPrice(decimal netAssetValue, decimal units, int decimals) => default;

    /// <summary>R11: the difference as a percentage of the correct price, to 2 decimals; above 0 when the published price was
    /// too high.</summary>
    public static decimal ErrorPercent(decimal published, decimal correct) => default;

    /// <summary>R11: whether the difference is at least <paramref name="thresholdPercent"/> of the correct price.</summary>
    public static bool ReachesThreshold(decimal published, decimal correct, decimal thresholdPercent) => default;

    /// <summary>R16: what the deal <paramref name="dealt"/> would have given more at <paramref name="correctPrice"/>, where it
    /// is <paramref name="correct"/>.</summary>
    public static DealDifference Difference(
        DealingInstructionKind kind, DealFigures dealt, DealFigures correct, decimal correctPrice, int moneyDecimals) => default;

    /// <summary>R17, R18: the line of one Account over the <paramref name="deals"/> it has in the error.</summary>
    public static CompensationFigures Line(IReadOnlyCollection<DealDifference> deals, decimal minimum, int unitDecimals) =>
        new(default, default, default, default, default, default);

    /// <summary>R19: the days whose value is that of <paramref name="day"/>: itself, and each day after it before the next
    /// pricing day.</summary>
    public static IReadOnlyList<DateOnly> DaysCarried(DateOnly day, IReadOnlyCollection<UnitPricingSettings> settings) => [];

    /// <summary>R19: the fee that the <paramref name="fees"/> of the days of an error have on <paramref name="overstatement"/>
    /// of value that was not there.</summary>
    public static decimal ManagementFeeExcess(IEnumerable<AccruedFee> fees, decimal overstatement) => default;

    /// <summary>R20: what the firm pays into the fund.</summary>
    public static decimal FirmPayment(decimal fundLoss, decimal managementFeeExcess, int moneyDecimals) => default;

    /// <summary>R26: how an Account that holds <paramref name="held"/> units now is put right; <paramref name="canPost"/>:
    /// whether money can be posted on it.</summary>
    public static CompensationRemedy Remedy(decimal held, decimal units, bool canPost) => (CompensationRemedy)(-1);
}
