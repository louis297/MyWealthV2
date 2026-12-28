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
    /// <summary>R21: the year to the latest 31 March on or before <paramref name="quarterEnd"/>, or the days since
    /// <paramref name="startDate"/> when the fund did not exist for the whole of it.</summary>
    public static (DateOnly From, DateOnly To, bool Estimate) PeriodOf(DateOnly startDate, DateOnly quarterEnd) => default;

    /// <summary>R21: from the <paramref name="valuations"/> and the <paramref name="accruals"/> of the days of the period; those of any
    /// other day are not read.</summary>
    public static FundChargesOfYear Of(
        DateOnly startDate, DateOnly quarterEnd, IEnumerable<FundValueOfDay> valuations, IEnumerable<FundChargeOfDay> accruals, int moneyDecimals) =>
        new(default, default, 0, false, false, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);
}
