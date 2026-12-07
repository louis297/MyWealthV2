using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Reports;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.UnitTests.Performance;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Application.Reports.CustomerPerformance;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;

/// <summary>
/// The worked example of performance-report §1.1: the performance of the Customer of customer-performance §1.1, read
/// at 01:15 UTC on 8 July 2026 with the choice "Since the first day", with the names the report prints. The fold of
/// each day uses the USD row of its own day, and a Saturday and a Sunday the row of the Friday before.
/// </summary>
internal static class PerformanceReportFixture
{
    public static readonly DateTimeOffset GeneratedAt = new(2026, 7, 8, 1, 15, 0, TimeSpan.Zero);

    public static readonly Guid CustomerId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");

    public static CustomerPerformanceNames Names => new(
        "North Advisory",
        "Ned North",
        new Dictionary<Guid, string> { [N1] = "Everyday", [U1] = "US shares" },
        ["Old broker"],
        new Dictionary<Guid, string>(),
        new Dictionary<string, int> { ["NZD"] = 2, ["USD"] = 2 });

    public static CustomerPerformanceBinding SinceTheFirstDay => new(CustomerId, null, null, "{}");

    /// <summary>The stored totals of N1 and U1 of each day (customer-performance §1.1).</summary>
    private static readonly Dictionary<DateOnly, (decimal N1, decimal? U1)> Stored = new()
    {
        [Jun(15)] = (60_000.00m, null), [Jun(16)] = (59_970.00m, null), [Jun(17)] = (60_170.00m, 0.00m), [Jun(18)] = (43_070.00m, 9_860.00m),
        [Jun(19)] = (43_270.00m, 9_850.00m), [Jun(20)] = (43_270.00m, 9_850.00m), [Jun(21)] = (43_270.00m, 9_850.00m),
        [Jun(22)] = (43_370.00m, 11_900.00m), [Jun(23)] = (43_170.00m, 11_825.00m), [Jun(24)] = (43_470.00m, 11_950.00m),
        [Jun(25)] = (43_570.00m, 12_000.00m), [Jun(26)] = (43_370.00m, 11_975.00m), [Jun(27)] = (43_370.00m, 11_975.00m),
        [Jun(28)] = (43_370.00m, 11_975.00m), [Jun(29)] = (38_470.00m, 12_050.00m), [Jun(30)] = (38_670.00m, 12_025.00m),
        [Jul(1)] = (38_770.00m, 12_100.00m), [Jul(2)] = (38_552.25m, 12_045.76m), [Jul(3)] = (38_852.25m, 12_145.76m),
        [Jul(4)] = (38_852.25m, 12_145.76m), [Jul(5)] = (38_852.25m, 12_145.76m)
    };

    /// <summary>The USD → NZD row each day folds with, and whether it is too old.</summary>
    private static (StoredRate Row, bool Stale) RowOf(DateOnly day)
    {
        var (rate, date) = day.Day switch
        {
            17 when day.Month == 6 => (1.7150m, Jun(17)),
            18 when day.Month == 6 => (1.7200m, Jun(18)),
            >= 19 and <= 21 when day.Month == 6 => (1.7250m, Jun(19)),
            22 when day.Month == 6 => (1.7300m, Jun(22)),
            23 when day.Month == 6 => (1.7280m, Jun(23)),
            >= 24 when day.Month == 6 => (1.7320m, Jun(24)),
            1 => (1.7400m, Jul(1)),
            2 => (1.7350m, Jul(2)),
            _ => (1.7380m, Jul(3))
        };
        return (new StoredRate(rate, date, "Frankfurter"), day == Jun(29) || day == Jun(30));
    }

    /// <summary>The folded day of §1.1: the NZD line, and from 17 June the USD line at the row of its day.</summary>
    public static FoldedDay Folded(DateOnly day)
    {
        var (n1, u1) = Stored[day];
        var lines = new List<FoldLine> { new("NZD", n1, FoldLineStatus.Folded, null, n1) };
        if (u1 is { } usd)
        {
            var (row, stale) = RowOf(day);
            lines.Add(stale
                ? new FoldLine("USD", usd, FoldLineStatus.StaleRate, row, null)
                : new FoldLine("USD", usd, FoldLineStatus.Folded, row, decimal.Round(usd * row.Rate, 2, MidpointRounding.AwayFromZero)));
        }

        var (value, complete) = CustomerExample.Folded[day];
        return new FoldedDay(day, new FoldedTotal("NZD", lines, value, complete), value, complete, u1 is null ? 1 : 2, 0, 0);
    }

    /// <summary>The read of the Customer from <paramref name="from"/> to <paramref name="to"/>, with the return of each account
    /// over its days of it.</summary>
    public static CustomerPerformanceRead Read(DateOnly from, DateOnly to, IReadOnlyList<ReturnFlow>? flows = null)
    {
        var result = Compute(from, to, flows);
        var days = new List<FoldedDay>();
        for (var day = result.From; day <= result.To; day = day.AddDays(1))
        {
            days.Add(Folded(day));
        }

        return new CustomerPerformanceRead(
            CustomerPerformanceStatus.Ok, "NZD", Jun(15), Jul(5), result, days,
            [new CustomerAccountReturn(N1, "NZD", AccountOf(N1, from, to)), new CustomerAccountReturn(U1, "USD", AccountOf(U1, from, to))]);
    }

    /// <summary>The whole period of §1.1.</summary>
    public static CustomerPerformanceRead Example => Read(Jun(15), Jul(5));

    /// <summary>The return of one account in its own currency over its days of the period (customer-performance R18).</summary>
    private static AccountReturn AccountOf(Guid account, DateOnly from, DateOnly to)
    {
        var legs = Flows.Where(flow => flow.AccountId == account)
            .Select(flow => flow with
            {
                Effect = flow.Effect == LegEffect.Internal ? LegEffect.Flow : flow.Effect,
                Amount = flow.AccountAmount
            })
            .ToList();
        var first = account == N1 ? Jun(15) : Jun(17);
        var start = from > first ? from : first;
        decimal Total(DateOnly day) => account == N1 ? Stored[day].N1 : Stored[day].U1!.Value;
        var opening = start == first ? 0m : Total(start.AddDays(-1));
        start = AccountReturn.PeriodStart(opening, start, to, legs);
        opening = start == first ? 0m : Total(start.AddDays(-1));
        var days = new List<ReturnDay>();
        for (var day = start; day <= to; day = day.AddDays(1))
        {
            days.Add(new ReturnDay(day, Total(day), true));
        }

        return AccountReturn.Compute(opening, true, days, legs);
    }

    /// <summary>A read of a Customer with one account in NZD, every day complete, from <paramref name="from"/>.</summary>
    public static CustomerPerformanceRead NzdRead(DateOnly from, IReadOnlyList<decimal> totals, IReadOnlyList<ReturnFlow> flows, decimal opening = 0m)
    {
        var days = totals.Select((total, i) => new ReturnDay(from.AddDays(i), total, true)).ToList();
        var result = AccountReturn.Compute(opening, true, days, flows);
        var folded = days.Select(day => new FoldedDay(
                day.Date,
                new FoldedTotal("NZD", [new FoldLine("NZD", day.Total!.Value, FoldLineStatus.Folded, null, day.Total)], day.Total.Value, true),
                day.Total.Value,
                true,
                1,
                0,
                0))
            .ToList();
        return new CustomerPerformanceRead(
            CustomerPerformanceStatus.Ok, "NZD", from, days[^1].Date, result, folded, [new CustomerAccountReturn(N1, "NZD", result)]);
    }

    public static ReturnFlow Deposit(DateOnly day, decimal amount) =>
        Leg(day, 10, N1, "NZD", LegEffect.Flow, amount, amount, T1, TransactionType.TransferIn);

    public static CustomerPerformanceContent Build(
        CustomerPerformanceRead? read = null, CustomerPerformanceBinding? snapshot = null, CustomerPerformanceNames? names = null) =>
        CustomerPerformanceReport.Build(read ?? Example, names ?? Names, snapshot ?? SinceTheFirstDay, GeneratedAt, GeneratedAt);
}
