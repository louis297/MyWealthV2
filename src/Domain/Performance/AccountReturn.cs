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

/// <summary>The amounts of the period as positive sums (R23). An amount that needs a value that is not there is none:
/// for an account only a security flow can lack one, for a Customer any leg in a currency not folded on its day
/// (customer-performance R17). <see cref="Fees"/> is the advisory fees and the trade fees together, none when either
/// is none (customer-statement R28).</summary>
public sealed record ReturnAmounts(
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? WithholdingTax,
    decimal? AdvisoryFees,
    decimal? TradeFees,
    decimal? Income,
    decimal? ForeignTax,
    decimal? Gain,
    decimal? GainBeforeAdvisoryFees,
    decimal? Fees);

/// <summary>One day of the period as the answer lists it (R26), with its contributed value (performance-report R4).</summary>
public sealed record ReturnDayResult(
    DateOnly Date,
    decimal? Value,
    bool Complete,
    decimal? MoneyIn,
    decimal? MoneyOut,
    decimal? AdvisoryFee,
    decimal? Contributed,
    ReturnDayStatus Status,
    decimal? Factor,
    decimal? GrossFactor,
    decimal? Index,
    decimal? GrossIndex);

/// <summary>
/// The performance of one account over a period of days (account-performance R13–R23): the two returns net and gross,
/// the amounts, the days, the flows and the months (performance-report R1–R3). Worked out by <see cref="Compute"/>, which reads no clock and no store.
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
    IReadOnlyList<ReturnFlow> Flows,
    IReadOnlyList<ReturnMonth> Months)
{
    /// <param name="openingValue">The total of the opening day, the day before the first of <paramref name="days"/>;
    /// 0 when the period starts at the account's first day (R4).</param>
    /// <param name="openingComplete">Whether the stored valuation of the opening day is complete.</param>
    /// <param name="days">Every day of the period, oldest first.</param>
    /// <param name="flows">The legs of the period with an effect; a leg outside the period is not read.</param>
    public static AccountReturn Compute(
        decimal openingValue, bool openingComplete, IReadOnlyList<ReturnDay> days, IReadOnlyList<ReturnFlow> flows)
    {
        ArgumentNullException.ThrowIfNull(days);
        ArgumentNullException.ThrowIfNull(flows);
        if (days.Count == 0)
        {
            throw new DomainException("A period has at least one day.");
        }

        var from = days[0].Date;
        var to = days[^1].Date;
        var legs = flows.Where(flow => flow.Date >= from && flow.Date <= to).ToList();
        var byDay = legs.ToLookup(flow => flow.Date);

        // R18: the first that applies. Only Ok has a figure; net and gross share the status.
        ReturnStatus? refused = !openingComplete ? ReturnStatus.OpeningIncomplete
            : !days[^1].Complete ? ReturnStatus.ClosingIncomplete
            : legs.Any(flow => LegEffects.IsExternal(flow.Effect, gross: true) && flow.Amount is null) ? ReturnStatus.FlowNotValued
            : null;
        var startValue = openingComplete ? openingValue : (decimal?)null;
        var walk = WalkDays(openingValue, startValue, days, byDay, link: refused is null);
        var none = new ReturnFigure(null, null);
        var status = refused ?? (walk.LinkedCount == 0 ? ReturnStatus.NoCapital : ReturnStatus.Ok);
        var timeWeighted = status != ReturnStatus.Ok
            ? new TimeWeightedReturn(status, false, 0, 0, null, none, none)
            : new TimeWeightedReturn(
                ReturnStatus.Ok, walk.BridgedDays > 0, walk.BridgedDays, walk.NoCapitalDays, walk.UnlinkedGain,
                Figure(walk.NetIndex, days.Count),
                Figure(walk.GrossIndex, days.Count));

        var endValue = days[^1].Complete ? days[^1].Total : null;

        // R26: the legs that are external flows in the net or the gross figures, in the order they were booked; for a
        // Customer also the internal movements (customer-performance R21). An account has none.
        var listed = legs
            .Where(flow => LegEffects.IsExternal(flow.Effect, gross: true) || flow.Effect == LegEffect.Internal)
            .OrderBy(flow => flow.BookedAt)
            .ThenBy(flow => flow.TransactionId)
            .ToList();

        return new AccountReturn(
            from,
            to,
            days.Count,
            startValue,
            endValue,
            AmountsOf(legs, startValue, endValue),
            timeWeighted,
            MoneyWeighted(openingValue, days, legs, refused, gross: false),
            MoneyWeighted(openingValue, days, legs, refused, gross: true),
            walk.Days,
            listed,
            ReturnMonths.Of(walk.Days));
    }

    /// <summary>R3: the day a period starts. When the opening value is 0 and <paramref name="from"/> has no money in, the
    /// first day from <paramref name="from"/> to <paramref name="to"/> that has money in; with no such day, <paramref name="from"/>.</summary>
    public static DateOnly PeriodStart(decimal openingValue, DateOnly from, DateOnly to, IReadOnlyList<ReturnFlow> flows)
    {
        ArgumentNullException.ThrowIfNull(flows);
        if (openingValue != 0m)
        {
            return from;
        }

        var funded = flows
            .Where(flow => flow.Date >= from && flow.Date <= to && LegEffects.IsExternal(flow.Effect, gross: false)
                           && (flow.Amount ?? flow.AccountAmount ?? flow.Quantity) > 0m)
            .Select(flow => (DateOnly?)flow.Date)
            .Min();
        return funded ?? from;
    }

    /// <summary>Decimal places of a factor and an index (R14, R16).</summary>
    public const int FactorDecimalPlaces = 10;

    /// <summary>Decimal places of a return in percent (R16).</summary>
    public const int PercentDecimalPlaces = 4;

    private sealed record Walk(
        IReadOnlyList<ReturnDayResult> Days,
        decimal NetIndex,
        decimal GrossIndex,
        int LinkedCount,
        int BridgedDays,
        int NoCapitalDays,
        decimal UnlinkedGain);

    /// <summary>
    /// R13–R17: each usable day closes the sub-period that starts at the usable day before it, or at the opening day; its
    /// factor is linked into the index of the net and of the gross figures. An incomplete day closes nothing and its
    /// total is not read. With <paramref name="link"/> false (a status other than Ok) the days are walked for their
    /// status only, with no factor and no index. Each day also has its contributed value (performance-report R4): the
    /// value at the start plus the money in less the money out up to the day, none from the first day with no money.
    /// </summary>
    private static Walk WalkDays(
        decimal openingValue, decimal? contributedStart, IReadOnlyList<ReturnDay> days, ILookup<DateOnly, ReturnFlow> byDay, bool link)
    {
        var contributed = contributedStart;
        var results = new List<ReturnDayResult>(days.Count);
        var start = days[0].Date.AddDays(-1);
        var startValue = openingValue;
        var (netIndex, grossIndex) = (1m, 1m);
        var (linked, bridgedDays, noCapitalDays, unlinkedGain) = (0, 0, 0, 0m);

        foreach (var day in days)
        {
            var dayFlows = byDay[day.Date].ToList();
            var moneyIn = Sum(dayFlows, gross: false, inflow: true);
            var moneyOut = Sum(dayFlows, gross: false, inflow: false);
            var advisoryFee = -Signed(dayFlows, LegEffect.AdvisoryFee);
            contributed = contributed + moneyIn - moneyOut;

            if (!day.Complete || day.Total is null)
            {
                bridgedDays++;
                results.Add(new ReturnDayResult(
                    day.Date, day.Total, day.Complete, moneyIn, moneyOut, advisoryFee, contributed, ReturnDayStatus.Incomplete, null, null, null, null));
                continue;
            }

            var value = day.Total.Value;
            var n = day.Date.DayNumber - start.DayNumber;
            var status = n == 1 ? ReturnDayStatus.Daily : ReturnDayStatus.Bridged;
            decimal? netFactor = null;
            decimal? grossFactor = null;
            if (link)
            {
                var window = SubPeriodFlows(byDay, start, day.Date);
                var net = Factor(startValue, value, window, start, n, gross: false);
                var gross = Factor(startValue, value, window, start, n, gross: true);
                (netFactor, grossFactor) = (net.Factor, gross.Factor);
                if (net.Factor is { } factor)
                {
                    netIndex = Round(netIndex * factor);
                    linked++;
                }
                else
                {
                    // R15: nothing was invested, so the gain has nothing to be a return on.
                    noCapitalDays++;
                    unlinkedGain += net.Gain;
                    status = ReturnDayStatus.NoCapital;
                }

                if (gross.Factor is { } factorGross)
                {
                    grossIndex = Round(grossIndex * factorGross);
                }
            }

            results.Add(new ReturnDayResult(
                day.Date, day.Total, day.Complete, moneyIn, moneyOut, advisoryFee, contributed, status, netFactor, grossFactor,
                link ? netIndex : null, link ? grossIndex : null));
            start = day.Date;
            startValue = value;
        }

        return new Walk(results, netIndex, grossIndex, linked, bridgedDays, noCapitalDays, unlinkedGain);
    }

    /// <summary>R19–R21: the internal rate of return with daily flows; never approximate.</summary>
    private static MoneyWeightedFigure MoneyWeighted(
        decimal openingValue, IReadOnlyList<ReturnDay> days, IReadOnlyList<ReturnFlow> legs, ReturnStatus? refused, bool gross)
    {
        if (refused is { } status)
        {
            return new MoneyWeightedFigure(status, null, null);
        }

        var from = days[0].Date;
        var flows = legs
            .Where(flow => LegEffects.IsExternal(flow.Effect, gross))
            .Select(flow => (Day: flow.Date.DayNumber - from.DayNumber + 1, Amount: flow.Amount!.Value))
            .ToList();
        if (openingValue == 0m && !flows.Any(flow => flow.Amount > 0m))
        {
            return new MoneyWeightedFigure(ReturnStatus.NoCapital, null, null);
        }

        var g = MoneyWeightedRate.Solve(openingValue, flows, days[^1].Total!.Value, days.Count);
        return g is { } rate
            ? new MoneyWeightedFigure(
                ReturnStatus.Ok,
                PercentOf(Math.Pow(rate, days.Count)),
                days.Count > DaysInAYear ? PercentOf(Math.Pow(rate, DaysInAYear)) : null)
            : new MoneyWeightedFigure(ReturnStatus.NoSolution, null, null);
    }

    /// <summary>R22: a return is annualised only for a period of more than one year of 365 days.</summary>
    public const int DaysInAYear = 365;

    /// <summary>R16, R22: the time-weighted return of an index, and annualised when the period is longer than a year.</summary>
    private static ReturnFigure Figure(decimal index, int dayCount) =>
        new(
            Percent(index),
            dayCount > DaysInAYear ? PercentOf(Math.Pow((double)index, (double)DaysInAYear / dayCount)) : null);

    /// <summary>
    /// R23: the amounts as positive sums. Money in and out are the external flows of the net figures by sign, so a flow
    /// and its Reversal are both counted; every other sum is signed, so a reversed leg lowers it. Money in and out
    /// need every flow valued, and the gain needs both ends too. A sum that holds a leg with no value is none
    /// (customer-performance R17).
    /// </summary>
    private static ReturnAmounts AmountsOf(IReadOnlyList<ReturnFlow> legs, decimal? startValue, decimal? endValue)
    {
        var moneyIn = Sum(legs, gross: false, inflow: true);
        var moneyOut = Sum(legs, gross: false, inflow: false);
        decimal? withholdingTax = legs.Any(flow => flow.Effect == LegEffect.WithholdingTax && flow.Amount is null)
            ? null
            : -legs.Where(flow => flow.Effect == LegEffect.WithholdingTax && flow.Amount < 0m).Sum(flow => flow.Amount!.Value);
        var advisoryFees = -Signed(legs, LegEffect.AdvisoryFee);
        var tradeFees = -Signed(legs, LegEffect.TradeFee);
        var gain = endValue - startValue - moneyIn + moneyOut;
        return new ReturnAmounts(
            moneyIn,
            moneyOut,
            withholdingTax,
            advisoryFees,
            tradeFees,
            Signed(legs, LegEffect.Income),
            -Signed(legs, LegEffect.ForeignTax),
            gain,
            gain + advisoryFees,
            advisoryFees + tradeFees);
    }

    /// <summary>The signed sum of the legs of <paramref name="effect"/>; none when one of them has no value
    /// (customer-performance R17).</summary>
    private static decimal? Signed(IEnumerable<ReturnFlow> legs, LegEffect effect)
    {
        var sum = 0m;
        foreach (var flow in legs.Where(flow => flow.Effect == effect))
        {
            if (flow.Amount is not { } amount)
            {
                return null;
            }

            sum += amount;
        }

        return sum;
    }

    private static decimal PercentOf(double growth) =>
        decimal.Round((decimal)((growth - 1d) * 100d), PercentDecimalPlaces, MidpointRounding.AwayFromZero);

    private static List<ReturnFlow> SubPeriodFlows(ILookup<DateOnly, ReturnFlow> byDay, DateOnly start, DateOnly end)
    {
        var window = new List<ReturnFlow>();
        for (var day = start.AddDays(1); day <= end; day = day.AddDays(1))
        {
            window.AddRange(byDay[day]);
        }

        return window;
    }

    /// <summary>
    /// R14, R15: <c>gain = V(b) − V(a) − ΣIn + ΣOut</c>, <c>capital = V(a) + Σ In(t) × (b − t + 1)/n − Σ Out(t) × (b − t)/n</c>,
    /// <c>factor = Round(1 + gain / capital, 10)</c>; no factor when the capital is 0 or below. Money in counts from the
    /// start of its day and money out from the end.
    /// </summary>
    private static (decimal? Factor, decimal Gain) Factor(
        decimal startValue, decimal endValue, IReadOnlyList<ReturnFlow> window, DateOnly start, int n, bool gross)
    {
        var end = start.AddDays(n);
        var gain = endValue - startValue;
        var capital = startValue;
        foreach (var flow in window.Where(flow => LegEffects.IsExternal(flow.Effect, gross)))
        {
            var amount = flow.Amount!.Value;
            var left = end.DayNumber - flow.Date.DayNumber;
            gain -= amount;
            capital += amount > 0m ? amount * (left + 1) / n : amount * left / n;
        }

        return capital > 0m ? (Round(1m + gain / capital), gain) : (null, gain);
    }

    private static decimal? Sum(IEnumerable<ReturnFlow> flows, bool gross, bool inflow)
    {
        var sum = 0m;
        foreach (var flow in flows.Where(flow => LegEffects.IsExternal(flow.Effect, gross)))
        {
            if (flow.Amount is not { } amount)
            {
                return null;
            }

            if (inflow ? amount > 0m : amount < 0m)
            {
                sum += Math.Abs(amount);
            }
        }

        return sum;
    }

    private static decimal Round(decimal value) =>
        decimal.Round(value, FactorDecimalPlaces, MidpointRounding.AwayFromZero);

    private static decimal Percent(decimal index) =>
        decimal.Round((index - 1m) * 100m, PercentDecimalPlaces, MidpointRounding.AwayFromZero);
}
