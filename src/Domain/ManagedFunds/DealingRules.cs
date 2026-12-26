namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The pricing day an instruction gets and its cut-off (docs/features/fund-dealing.md R5).</summary>
public readonly record struct DealingDay(DateOnly PricingDay, DateTimeOffset CutOffAt);

/// <summary>What a redemption cancels and pays (docs/features/fund-dealing.md R16). <see cref="AllUnits"/>: the account holds
/// no unit after it.</summary>
public readonly record struct RedemptionDeal(decimal Units, decimal Money, bool AllUnits);

/// <summary>A waiting redemption as the reserved units of its account see it (docs/features/fund-dealing.md R10).</summary>
public readonly record struct WaitingRedemption(RedemptionForm Form, decimal? Units);

/// <summary>The arithmetic of dealing: the cut-off and the pricing day of an entry, the units of an application, the units and
/// the money of a redemption, and the reserved units (docs/features/fund-dealing.md R5, R10, R15, R16). Reads no clock and no
/// store.</summary>
public static class DealingRules
{
    /// <summary>R5: <paramref name="day"/> at <paramref name="cutOffTime"/>, in UTC.</summary>
    public static DateTimeOffset CutOff(DateOnly day, TimeOnly cutOffTime) => default;

    /// <summary>R5: the earliest pricing day, not before <paramref name="firstDay"/>, whose cut-off is after
    /// <paramref name="enteredAt"/>, by the <paramref name="settings"/> of the fund.</summary>
    public static DealingDay PricingDayFor(
        DateTimeOffset enteredAt, DateOnly firstDay, IReadOnlyCollection<UnitPricingSettings> settings) => default;

    /// <summary>R18: the first pricing day after <paramref name="day"/>.</summary>
    public static DateOnly NextPricingDay(DateOnly day, IReadOnlyCollection<UnitPricingSettings> settings) => default;

    /// <summary>R15: the units that <paramref name="amount"/> buys at <paramref name="price"/>, rounded down.</summary>
    public static decimal UnitsFor(decimal amount, decimal price, int unitDecimals) => 0m;

    /// <summary>R16: what a redemption of an account that holds <paramref name="held"/> units cancels and pays.
    /// <paramref name="requested"/> is the units of the form <see cref="RedemptionForm.Units"/> or the amount of the form
    /// <see cref="RedemptionForm.Amount"/>.</summary>
    public static RedemptionDeal Redeem(
        RedemptionForm form, decimal? requested, decimal price, decimal held, decimal minimumHolding, int unitDecimals, int moneyDecimals) =>
        default;

    /// <summary>R10: the units of an account that its <paramref name="waiting"/> redemptions reserve, at most what it
    /// holds.</summary>
    public static decimal ReservedUnits(IEnumerable<WaitingRedemption> waiting, decimal held) => 0m;
}
