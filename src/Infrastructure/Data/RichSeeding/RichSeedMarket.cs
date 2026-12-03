using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R22: the prices and rates of the seed window. Each series is its opening value times a factor that
/// walks away from 1 on <see cref="AnchorDay"/>, the last day of TestSeed's history, so the two histories meet without a
/// jump. The walk forward and the walk back each draw from their own generator, so a day's factor depends only on the
/// seed number, the series and the day, not on the run day.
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
    /// stored rows in the seed window; <paramref name="opening"/> is the opening value, or null when there is none.
    /// </summary>
    public static SeriesPlan PlanSeries(
        int seed,
        string key,
        SeedWindow window,
        IReadOnlyDictionary<DateOnly, decimal> stored,
        decimal? opening,
        bool weekdaysOnly,
        int decimals) =>
        new(false, new Dictionary<DateOnly, decimal>());

    /// <summary>R11, R14: the opening value of a price series, the stored row of 2026-01-01, else the demo catalog's.</summary>
    public static decimal? OpeningPrice(string symbol, decimal? storedOnOpeningDay) => null;

    private static double Step(Random random) => (random.NextDouble() * 2 - 1) * MaxStep;

    /// <summary>Within <c>1 ± 0.4</c> however far the walk goes.</summary>
    private static decimal ToFactor(double level) =>
        decimal.Round((decimal)(1 + Reach * Math.Tanh(level)), 6, MidpointRounding.AwayFromZero);
}

/// <summary>The rows the seed writes for one series, and whether the series is live (rich-seed-outside-development R12).</summary>
public sealed record SeriesPlan(bool Live, IReadOnlyDictionary<DateOnly, decimal> Rows);

/// <summary>Rich-demo-seed R22: writes the prices and rates of the seed window where no row exists.</summary>
public static class RichSeedMarketStep
{
    public static async Task RunAsync(
        IServiceProvider services, RichSeedSettings settings, SeedWindow window, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();

        var instruments = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(instrument => new
            {
                instrument.Id,
                instrument.Symbol,
                Opening = db.InstrumentPrices
                    .Where(price => price.InstrumentId == instrument.Id && price.AsOfDate == RichSeedMarket.OpeningDay)
                    .Select(price => (decimal?)price.Price)
                    .FirstOrDefault()
            })
            .Where(instrument => instrument.Opening != null)
            .ToListAsync(cancellationToken);

        foreach (var instrument in instruments)
        {
            var known = (await db.InstrumentPrices.AsNoTracking()
                    .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate >= window.From && row.AsOfDate <= window.To)
                    .Select(row => row.AsOfDate)
                    .ToListAsync(cancellationToken))
                .ToHashSet();
            var factors = RichSeedMarket.Series(settings.Seed, instrument.Symbol, window.From, window.To);
            foreach (var day in Days(window).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday))
            {
                if (known.Contains(day))
                {
                    continue;
                }

                db.InstrumentPrices.Add(new InstrumentPrice
                {
                    InstrumentId = instrument.Id,
                    Price = decimal.Round(instrument.Opening!.Value * factors[day], 2, MidpointRounding.AwayFromZero),
                    AsOfDate = day,
                    Source = "EODHD",
                    FetchedAt = Earlier(new DateTimeOffset(day.AddDays(1).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), now)
                });
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        var pairs = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate == RichSeedMarket.OpeningDay)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency, row.Rate })
            .ToListAsync(cancellationToken);
        foreach (var pair in pairs)
        {
            var known = (await db.FxRates.AsNoTracking()
                    .Where(row => row.BaseCurrency == pair.BaseCurrency && row.QuoteCurrency == pair.QuoteCurrency
                        && row.AsOfDate >= window.From && row.AsOfDate <= window.To)
                    .Select(row => row.AsOfDate)
                    .ToListAsync(cancellationToken))
                .ToHashSet();
            var factors = RichSeedMarket.Series(
                settings.Seed, $"{pair.BaseCurrency.Trim()}|{pair.QuoteCurrency.Trim()}", window.From, window.To);
            foreach (var day in Days(window))
            {
                if (known.Contains(day))
                {
                    continue;
                }

                db.FxRates.Add(new FxRate
                {
                    BaseCurrency = pair.BaseCurrency,
                    QuoteCurrency = pair.QuoteCurrency,
                    Rate = decimal.Round(pair.Rate * factors[day], 8, MidpointRounding.AwayFromZero),
                    AsOfDate = day,
                    Source = "Frankfurter",
                    FetchedAt = Earlier(new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), now)
                });
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static DateTimeOffset Earlier(DateTimeOffset first, DateTimeOffset second) => first < second ? first : second;

    private static IEnumerable<DateOnly> Days(SeedWindow window)
    {
        for (var day = window.From; day <= window.To; day = day.AddDays(1))
        {
            yield return day;
        }
    }
}
