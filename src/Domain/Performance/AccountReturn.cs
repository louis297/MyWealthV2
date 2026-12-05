namespace MyWealthV2.Domain.Performance;

/// <summary>A return of the period as a percentage, and annualised when the period is longer than 365 days (R22).</summary>
public sealed record ReturnFigure(decimal? ReturnPercent, decimal? AnnualisedPercent);

/// <summary>A money-weighted return with its own status (R21).</summary>
public sealed record MoneyWeightedFigure(ReturnStatus Status, decimal? ReturnPercent, decimal? AnnualisedPercent);

/// <summary>The time-weighted return, net and gross, which share one status (R13–R18).</summary>
public sealed record TimeWeightedReturn(
    ReturnStatus Status,
    bool Approximate,
    int BridgedDays,
    int NoCapitalDays,
    decimal? UnlinkedGain,
    ReturnFigure Net,
    ReturnFigure Gross);

/// <summary>The amounts of the period as positive sums (R23). An amount that needs a value that is not there is none.</summary>
public sealed record ReturnAmounts(
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal WithholdingTax,
    decimal AdvisoryFees,
    decimal TradeFees,
    decimal Income,
    decimal ForeignTax,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees);

/// <summary>One day of the period as the answer lists it (R26).</summary>
public sealed record ReturnDayResult(
    DateOnly Date,
    decimal? Value,
    bool Complete,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal AdvisoryFee,
    ReturnDayStatus Status,
    decimal? Factor,
    decimal? GrossFactor,
    decimal? Index,
    decimal? GrossIndex);

/// <summary>
/// The performance of one account over a period of days (account-performance R13–R23): the two returns net and gross,
/// the amounts, the days and the flows. Worked out by <see cref="Compute"/>, which reads no clock and no store.
/// </summary>
public sealed record AccountReturn(
    DateOnly From,
    DateOnly To,
    int DayCount,
    decimal? StartValue,
    decimal? EndValue,
    ReturnAmounts Amounts,
    TimeWeightedReturn TimeWeighted,
    MoneyWeightedFigure MoneyWeightedNet,
    MoneyWeightedFigure MoneyWeightedGross,
    IReadOnlyList<ReturnDayResult> Days,
    IReadOnlyList<ReturnFlow> Flows)
{
    /// <param name="openingValue">The total of the opening day, the day before the first of <paramref name="days"/>;
    /// 0 when the period starts at the account's first day (R4).</param>
    /// <param name="openingComplete">Whether the stored valuation of the opening day is complete.</param>
    /// <param name="days">Every day of the period, oldest first.</param>
    /// <param name="flows">The legs of the period with an effect; a leg outside the period is not read.</param>
    public static AccountReturn Compute(
        decimal openingValue, bool openingComplete, IReadOnlyList<ReturnDay> days, IReadOnlyList<ReturnFlow> flows)
    {
        var none = new ReturnFigure(null, null);
        return new AccountReturn(
            days[0].Date,
            days[^1].Date,
            days.Count,
            null,
            null,
            new ReturnAmounts(null, null, 0m, 0m, 0m, 0m, 0m, null, null),
            new TimeWeightedReturn(ReturnStatus.Ok, false, 0, 0, null, none, none),
            new MoneyWeightedFigure(ReturnStatus.Ok, null, null),
            new MoneyWeightedFigure(ReturnStatus.Ok, null, null),
            days.Select(day => new ReturnDayResult(day.Date, day.Total, day.Complete, null, null, 0m, ReturnDayStatus.Daily, null, null, null, null))
                .ToList(),
            []);
    }
}
