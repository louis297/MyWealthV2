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
    public static DateTimeOffset CutOff(DateOnly day, TimeOnly cutOffTime) =>
        new(day.ToDateTime(cutOffTime), TimeSpan.Zero);

    /// <summary>R5: the earliest pricing day, not before <paramref name="firstDay"/>, whose cut-off is after
    /// <paramref name="enteredAt"/>, by the <paramref name="settings"/> of the fund.</summary>
    public static DealingDay PricingDayFor(
        DateTimeOffset enteredAt, DateOnly firstDay, IReadOnlyCollection<UnitPricingSettings> settings)
    {
        // The cut-off of a day before the day of the entry has passed, whatever its time.
        var today = DateOnly.FromDateTime(enteredAt.UtcDateTime);
        for (var day = today > firstDay ? today : firstDay; ; day = day.AddDays(1))
        {
            var row = UnitPricingSettings.On(settings, day);
            if (row.IsPricingDay(day) && CutOff(day, row.CutOffTime) is var cutOff && cutOff > enteredAt)
            {
                return new DealingDay(day, cutOff);
            }
        }
    }

    /// <summary>R18: the first pricing day after <paramref name="day"/>.</summary>
    public static DateOnly NextPricingDay(DateOnly day, IReadOnlyCollection<UnitPricingSettings> settings)
    {
        do
        {
            day = day.AddDays(1);
        }
        while (!UnitPricingSettings.On(settings, day).IsPricingDay(day));

        return day;
    }

    /// <summary>R15: the units that <paramref name="amount"/> buys at <paramref name="price"/>, rounded down.</summary>
    public static decimal UnitsFor(decimal amount, decimal price, int unitDecimals) =>
        decimal.Round(amount / price, unitDecimals, MidpointRounding.ToZero);

    /// <summary>R16: what a redemption of an account that holds <paramref name="held"/> units cancels and pays.
    /// <paramref name="requested"/> is the units of the form <see cref="RedemptionForm.Units"/> or the amount of the form
    /// <see cref="RedemptionForm.Amount"/>.</summary>
    public static RedemptionDeal Redeem(
        RedemptionForm form, decimal? requested, decimal price, decimal held, decimal minimumHolding, int unitDecimals, int moneyDecimals)
    {
        if (held <= 0m)
        {
            throw new DomainException("An account that holds no unit has nothing to redeem.");
        }

        var asked = form switch
        {
            RedemptionForm.Units => Requested(requested),
            RedemptionForm.Amount => decimal.Round(Requested(requested) / price, unitDecimals, MidpointRounding.ToPositiveInfinity),
            RedemptionForm.All => held,
            _ => throw new DomainException($"{form} is not a form of a redemption.")
        };
        var units = asked > held || held - asked < minimumHolding ? held : asked;

        // The amount is paid as it was asked for only when the units are those it was worked out to.
        var money = form == RedemptionForm.Amount && units == asked
            ? Requested(requested)
            : decimal.Round(units * price, moneyDecimals, MidpointRounding.ToZero);
        return new RedemptionDeal(units, money, units == held);
    }

    /// <summary>R10: the units of an account that its <paramref name="waiting"/> redemptions reserve, at most what it
    /// holds.</summary>
    public static decimal ReservedUnits(IEnumerable<WaitingRedemption> waiting, decimal held)
    {
        var redemptions = waiting.ToList();
        return redemptions.Any(redemption => redemption.Form != RedemptionForm.Units)
            ? held
            : Math.Min(held, redemptions.Sum(redemption => redemption.Units ?? 0m));
    }

    private static decimal Requested(decimal? requested) =>
        requested ?? throw new DomainException("A redemption by units or by amount says how much.");
}
