namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The arithmetic of the fund charges: the management fee of a day, the daily amount of an expense, what is payable,
/// the amount of a payment and the day the management fee is paid through (docs/features/fund-charges.md R7, R14, R18, R23,
/// R24). Reads no clock and no store.</summary>
public static class FundChargeRules
{
    /// <summary>R14, R15: a day is kept to 8 decimals.</summary>
    public const int AccrualDecimals = 8;

    /// <summary>R14: the divisor of every year, a leap year too.</summary>
    public const int DaysInYear = 365;

    /// <summary>R14: the fee of a day at <paramref name="ratePercent"/> a year on <paramref name="assets"/>.</summary>
    public static decimal ManagementFee(decimal assets, decimal ratePercent) =>
        decimal.Round(ratePercent / 100m * assets / DaysInYear, AccrualDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R7: the days from <paramref name="from"/> to <paramref name="to"/>, both counted.</summary>
    public static int Days(DateOnly from, DateOnly to) => to.DayNumber - from.DayNumber + 1;

    /// <summary>R7: <paramref name="amount"/> spread evenly over <paramref name="days"/>.</summary>
    public static decimal DailyAmount(decimal amount, int days) =>
        decimal.Round(amount / days, AccrualDecimals, MidpointRounding.AwayFromZero);

    /// <summary>R18: what the fund owes for a charge: what it has accrued, to the cent, less what was paid.</summary>
    public static decimal Payable(decimal accrued, decimal paid, int decimalPlaces) =>
        decimal.Round(accrued, decimalPlaces, MidpointRounding.AwayFromZero) - paid;

    /// <summary>R23: what the next payment of a charge pays: what it has accrued through its last day, to the cent, less the
    /// payments before it. 0 or less: nothing is paid.</summary>
    public static decimal PaymentAmount(decimal accruedThrough, decimal earlierPayments, int decimalPlaces) =>
        Payable(accruedThrough, earlierPayments, decimalPlaces);

    /// <summary>R23: the average of the bases of a payment, whose sum is <paramref name="baseTotal"/>, to 4 decimals.</summary>
    public static decimal AverageBase(decimal baseTotal, int days) =>
        decimal.Round(baseTotal / days, 4, MidpointRounding.AwayFromZero);

    /// <summary>R24: the last day of the latest calendar month that has ended on or before
    /// <paramref name="valuedThrough"/>.</summary>
    public static DateOnly BillingDate(DateOnly valuedThrough)
    {
        // The day before the first of the month of the next day: that month has not ended.
        var next = valuedThrough.AddDays(1);
        return new DateOnly(next.Year, next.Month, 1).AddDays(-1);
    }
}
