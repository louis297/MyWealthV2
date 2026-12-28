namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What the fund valuation of a day says of the value of the fund.</summary>
public readonly record struct FundValueOfDay(DateOnly Date, decimal NetAssetValue, bool Complete);

/// <summary>What a fund was charged on a day for one kind of charge (fund-charges R16).</summary>
public readonly record struct FundChargeOfDay(DateOnly Date, FundChargeKind Kind, decimal Amount, bool Complete);

/// <summary>
/// The fund charges of the latest year to 31 March, as a percentage of the average net asset value (docs/features/fund-update.md R21).
/// For a fund that is younger they are an estimate: the charges since it started, as a rate for a year. Every percentage is <c>null</c>
/// when the average is 0 or below.
/// </summary>
public sealed record FundChargesOfYear(
    DateOnly From,
    DateOnly To,
    int Days,
    bool Estimate,
    bool Complete,
    decimal AverageNetAssetValue,
    decimal ManagementFee,
    decimal Expenses,
    decimal? TotalPercent,
    decimal? ManagementAndAdministrationPercent,
    decimal? ManagersBasicFeePercent,
    decimal? OtherManagementAndAdministrationPercent,
    decimal? PerformanceBasedFeesPercent)
{
    private const int DaysInAYear = 365;

    /// <summary>R21: the year to the latest 31 March on or before <paramref name="quarterEnd"/>, or the days since
    /// <paramref name="startDate"/> when the fund did not exist for the whole of it.</summary>
    public static (DateOnly From, DateOnly To, bool Estimate) PeriodOf(DateOnly startDate, DateOnly quarterEnd)
    {
        var yearEnd = LastMarch(quarterEnd);
        var first = new DateOnly(yearEnd.Year - 1, 4, 1);
        return startDate <= first ? (first, yearEnd, false) : (startDate, quarterEnd, true);
    }

    /// <summary>The latest 31 March on or before <paramref name="day"/>.</summary>
    internal static DateOnly LastMarch(DateOnly day)
    {
        var march = new DateOnly(day.Year, 3, 31);
        return march <= day ? march : march.AddYears(-1);
    }

    /// <summary>R21: from the <paramref name="valuations"/> and the <paramref name="accruals"/> of the days of the period; those of any
    /// other day are not read.</summary>
    public static FundChargesOfYear Of(
        DateOnly startDate, DateOnly quarterEnd, IEnumerable<FundValueOfDay> valuations, IEnumerable<FundChargeOfDay> accruals, int moneyDecimals)
    {
        ArgumentNullException.ThrowIfNull(valuations);
        ArgumentNullException.ThrowIfNull(accruals);
        var (from, to, estimate) = PeriodOf(startDate, quarterEnd);
        var values = valuations.Where(value => value.Date >= from && value.Date <= to).ToList();
        var charges = accruals.Where(charge => charge.Date >= from && charge.Date <= to).ToList();
        var days = to.DayNumber - from.DayNumber + 1;
        var average = decimal.Round(values.Sum(value => value.NetAssetValue) / days, moneyDecimals, MidpointRounding.AwayFromZero);
        var managementFee = charges.Where(charge => charge.Kind == FundChargeKind.ManagementFee).Sum(charge => charge.Amount);
        var expenses = charges.Where(charge => charge.Kind == FundChargeKind.Expense).Sum(charge => charge.Amount);
        return new FundChargesOfYear(
            from, to, days, estimate,
            values.TrueForAll(value => value.Complete) && charges.TrueForAll(charge => charge.Complete),
            average, managementFee, expenses,
            Percent(managementFee + expenses), Percent(managementFee + expenses), Percent(managementFee), Percent(expenses), Percent(0m));

        // Each is rounded by itself: the two parts can differ from the total by 0.01.
        decimal? Percent(decimal charge) => average <= 0m
            ? null
            : decimal.Round((estimate ? charge * DaysInAYear / days : charge) / average * 100m, 2, MidpointRounding.AwayFromZero);
    }
}
