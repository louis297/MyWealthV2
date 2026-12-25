using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-seed-outside-development R12–R14 (formerly rich-demo-seed R22): the walk of the prices and rates of the seed
/// window. A series that is not live is its opening value times a factor that walks away from 1 on
/// <see cref="AnchorDay"/>, the last day of TestSeed's history, so the two histories meet without a jump; a live series
/// is continued backwards from its first stored row by the same walk. The walk forward and the walk back each draw from
/// their own generator, so a day's factor depends only on the seed number, the series and the day, not on the run day.
/// </summary>
public static class RichSeedMarket
{
    /// <summary>The last day of TestSeed's price and rate history, where every series equals its opening value.</summary>
    public static readonly DateOnly AnchorDay = new(2026, 3, 31);

    /// <summary>The day TestSeed writes the opening prices and rates.</summary>
    public static readonly DateOnly OpeningDay = new(2026, 1, 1);

    private const double MaxStep = 0.03;
    private const double Reach = 0.4;

    public static decimal Factor(int seed, string key, DateOnly day) => Series(seed, key, day, day)[day];

    /// <summary>The factor of every day from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static IReadOnlyDictionary<DateOnly, decimal> Series(int seed, string key, DateOnly from, DateOnly to)
    {
        var factors = new Dictionary<DateOnly, decimal>();
        if (from <= AnchorDay && AnchorDay <= to)
        {
            factors[AnchorDay] = 1m;
        }

        if (to > AnchorDay)
        {
            var random = RichSeedRandom.For(seed, $"market:{key}", 1);
            var level = 0d;
            for (var day = AnchorDay.AddDays(1); day <= to; day = day.AddDays(1))
            {
                level += Step(random);
                if (day >= from)
                {
                    factors[day] = ToFactor(level);
                }
            }
        }

        if (from < AnchorDay)
        {
            var random = RichSeedRandom.For(seed, $"market:{key}", 2);
            var level = 0d;
            for (var day = AnchorDay.AddDays(-1); day >= from; day = day.AddDays(-1))
            {
                level += Step(random);
                if (day <= to)
                {
                    factors[day] = ToFactor(level);
                }
            }
        }

        return factors;
    }

    /// <summary>Rich-seed-outside-development R16: the source of every price and rate the rich seed writes.</summary>
    public const string Source = "Seed";

    /// <summary>R12: a series is live when it has a stored row in the last this many days of the seed window.</summary>
    public const int LiveDays = 7;

    /// <summary>
    /// Rich-seed-outside-development R12–R14: the rows the seed writes for one series. <paramref name="stored"/> holds the
    /// stored rows from the start of the seed window through the run day; <paramref name="opening"/> is the opening value,
    /// or null when there is none.
    /// </summary>
    public static SeriesPlan PlanSeries(
        int seed,
        string key,
        SeedWindow window,
        IReadOnlyDictionary<DateOnly, decimal> stored,
        decimal? opening,
        bool weekdaysOnly,
        int decimals)
    {
        var rows = new Dictionary<DateOnly, decimal>();
        var live = stored.Keys.Any(day => day >= window.RunDay.AddDays(-LiveDays) && day <= window.To);
        if (live)
        {
            // R13: continued backwards only, from its earliest stored row in the window, so it meets that row
            // without a step. Nothing is written after it: a day without a row there stays without one.
            var first = stored.Keys.Where(day => day >= window.From && day <= window.To).Min();
            var factors = Series(seed, key, window.From, first);
            var firstValue = stored[first];
            for (var day = window.From; day < first; day = day.AddDays(1))
            {
                if (!weekdaysOnly || IsWeekday(day))
                {
                    rows[day] = decimal.Round(firstValue * factors[day] / factors[first], decimals, MidpointRounding.AwayFromZero);
                }
            }

            return new SeriesPlan(true, rows);
        }

        // R14: any other series gets every day of the window without a row, from its opening value, and the run day too
        // (market-data-on-demand R8).
        if (opening is not { } value)
        {
            return new SeriesPlan(false, rows);
        }

        var walk = Series(seed, key, window.From, window.RunDay);
        for (var day = window.From; day <= window.RunDay; day = day.AddDays(1))
        {
            if ((!weekdaysOnly || IsWeekday(day)) && !stored.ContainsKey(day))
            {
                rows[day] = decimal.Round(value * walk[day], decimals, MidpointRounding.AwayFromZero);
            }
        }

        return new SeriesPlan(false, rows);
    }

    /// <summary>
    /// Market-data-on-demand R2–R4: the rows a top-up writes for one series whose latest stored row is
    /// <paramref name="latest"/>, through <paramref name="runDay"/>.
    /// </summary>
    public static IReadOnlyDictionary<DateOnly, decimal> PlanTopUp(
        int seed, string key, LatestRow? latest, DateOnly runDay, bool weekdaysOnly, int decimals)
    {
        var rows = new Dictionary<DateOnly, decimal>();

        // R4: a series with no row, or whose latest row a job wrote, is never topped up.
        if (latest is not { } last || last.Source != Source || last.Day >= runDay)
        {
            return rows;
        }

        // R3: the factor of a day does not depend on the run day, so this continues the walk of the full run.
        var factors = Series(seed, key, last.Day, runDay);
        for (var day = last.Day.AddDays(1); day <= runDay; day = day.AddDays(1))
        {
            if (!weekdaysOnly || IsWeekday(day))
            {
                rows[day] = decimal.Round(last.Value * factors[day] / factors[last.Day], decimals, MidpointRounding.AwayFromZero);
            }
        }

        return rows;
    }

    /// <summary>R11, R14: the opening value of a price series, the stored row of 2026-01-01, else the demo catalog's.</summary>
    public static decimal? OpeningPrice(string symbol, decimal? storedOnOpeningDay) =>
        storedOnOpeningDay
        ?? DemoCatalog.Instruments.FirstOrDefault(instrument => instrument.Symbol == symbol)?.OpeningPrice;

    public static bool IsWeekday(DateOnly day) => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;

    private static double Step(Random random) => (random.NextDouble() * 2 - 1) * MaxStep;

    /// <summary>Within <c>1 ± 0.4</c> however far the walk goes.</summary>
    private static decimal ToFactor(double level) =>
        decimal.Round((decimal)(1 + Reach * Math.Tanh(level)), 6, MidpointRounding.AwayFromZero);
}

/// <summary>The rows the seed writes for one series, and whether the series is live (rich-seed-outside-development R12).</summary>
public sealed record SeriesPlan(bool Live, IReadOnlyDictionary<DateOnly, decimal> Rows);

/// <summary>The latest stored row of a series: its day, its value and its source (market-data-on-demand R2).</summary>
public readonly record struct LatestRow(DateOnly Day, decimal Value, string Source);

/// <summary>How many series were live and how many were written in full (rich-seed-outside-development R18).</summary>
public sealed record RichSeedMarketSummary(int LivePrices, int FullPrices, int LiveRates, int FullRates);

/// <summary>
/// Rich-seed-outside-development R12–R16 (formerly rich-demo-seed R22): writes the prices and rates of the seed window.
/// A live series is continued backwards only; any other series gets every missing day from its opening value. Every row
/// it writes has the source <see cref="RichSeedMarket.Source"/>.
/// </summary>
public static class RichSeedMarketStep
{
    public static async Task<RichSeedMarketSummary> RunAsync(
        IServiceProvider services, RichSeedSettings settings, SeedWindow window, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        // R15: every active instrument of tenant demo, but never a unit of a managed fund (fund-units R7).
        var instruments = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive
                && instrument.ManagedFundId == null
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .OrderBy(instrument => instrument.Symbol)
            .Select(instrument => new
            {
                instrument.Id,
                instrument.Symbol,
                Opening = db.InstrumentPrices
                    .Where(price => price.InstrumentId == instrument.Id && price.AsOfDate == RichSeedMarket.OpeningDay)
                    .Select(price => (decimal?)price.Price)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        int livePrices = 0, fullPrices = 0;
        foreach (var instrument in instruments)
        {
            var stored = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate >= window.From && row.AsOfDate <= window.RunDay)
                .ToDictionaryAsync(row => row.AsOfDate, row => row.Price, cancellationToken);
            var plan = RichSeedMarket.PlanSeries(
                settings.Seed, instrument.Symbol, window, stored, RichSeedMarket.OpeningPrice(instrument.Symbol, instrument.Opening),
                weekdaysOnly: true, decimals: 2);
            if (plan.Live)
            {
                livePrices++;
            }
            else if (plan.Rows.Count > 0)
            {
                fullPrices++;
            }

            foreach (var (day, price) in plan.Rows)
            {
                db.InstrumentPrices.Add(new InstrumentPrice
                {
                    InstrumentId = instrument.Id,
                    Price = price,
                    AsOfDate = day,
                    Source = RichSeedMarket.Source,
                    FetchedAt = Earlier(new DateTimeOffset(day.AddDays(1).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), now)
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        // R15: every directed pair that has a stored row.
        var pairs = (await db.FxRates.AsNoTracking()
                .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
                .Distinct()
                .ToListAsync(cancellationToken))
            .OrderBy(pair => pair.BaseCurrency).ThenBy(pair => pair.QuoteCurrency)
            .ToList();
        int liveRates = 0, fullRates = 0;
        foreach (var pair in pairs)
        {
            var rows = await db.FxRates.AsNoTracking()
                .Where(row => row.BaseCurrency == pair.BaseCurrency && row.QuoteCurrency == pair.QuoteCurrency
                    && ((row.AsOfDate >= window.From && row.AsOfDate <= window.RunDay) || row.AsOfDate == RichSeedMarket.OpeningDay))
                .Select(row => new { row.AsOfDate, row.Rate })
                .ToListAsync(cancellationToken);
            var stored = rows.Where(row => row.AsOfDate >= window.From && row.AsOfDate <= window.RunDay)
                .ToDictionary(row => row.AsOfDate, row => row.Rate);
            var opening = rows.Where(row => row.AsOfDate == RichSeedMarket.OpeningDay).Select(row => (decimal?)row.Rate).FirstOrDefault();
            var plan = RichSeedMarket.PlanSeries(
                settings.Seed, $"{pair.BaseCurrency.Trim()}|{pair.QuoteCurrency.Trim()}", window, stored, opening,
                weekdaysOnly: false, decimals: 8);
            if (plan.Live)
            {
                liveRates++;
            }
            else if (plan.Rows.Count > 0)
            {
                fullRates++;
            }

            foreach (var (day, rate) in plan.Rows)
            {
                db.FxRates.Add(new FxRate
                {
                    BaseCurrency = pair.BaseCurrency,
                    QuoteCurrency = pair.QuoteCurrency,
                    Rate = rate,
                    AsOfDate = day,
                    Source = RichSeedMarket.Source,
                    FetchedAt = Earlier(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), now)
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        return new RichSeedMarketSummary(livePrices, fullPrices, liveRates, fullRates);
    }

    private static DateTimeOffset Earlier(DateTimeOffset first, DateTimeOffset second) => first < second ? first : second;
}
