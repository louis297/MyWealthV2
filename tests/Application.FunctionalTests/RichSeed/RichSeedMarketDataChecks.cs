using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-seed-outside-development R13–R16 (formerly rich-demo-seed R22): in a Development database no series is live, so
// every weekday gets a price and every day a rate over the seed window, only where no row exists, with the source Seed.
internal static class RichSeedMarketDataChecks
{
    private static RichSeedSettings Small => RichSeedWholeRunTests.Settings;
    private static readonly DateOnly OpeningDay = new(2026, 1, 1);

    internal static async Task Run_WritesAPriceForEveryWeekdayOfTheWindow_ForEachPricedDemoInstrument()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var priced = await PricedDemoInstrumentsAsync(db);
        priced.ShouldNotBeEmpty();
        var weekdays = Days(window).Where(day => day.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday).ToList();
        foreach (var instrument in priced)
        {
            var days = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate >= window.From && row.AsOfDate <= window.To)
                .Select(row => row.AsOfDate)
                .ToListAsync();
            days.Order().ToList().ShouldBe(weekdays, $"{instrument.Symbol} has a price for each weekday");
        }
    }

    internal static async Task Run_KeepsEveryPriceWithinFortyPercentOfItsOpening()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var instrument in await PricedDemoInstrumentsAsync(db))
        {
            var opening = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id && row.AsOfDate == OpeningDay)
                .Select(row => row.Price)
                .SingleAsync();
            var prices = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id)
                .Select(row => row.Price)
                .ToListAsync();
            prices.ShouldAllBe(price => price >= opening * 0.6m - 0.01m && price <= opening * 1.4m + 0.01m);
        }
    }

    internal static async Task Run_WritesARateForEveryDayOfTheWindow_ForEachSeededPair()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var pairs = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate == OpeningDay)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
            .ToListAsync();
        pairs.ShouldNotBeEmpty();
        foreach (var pair in pairs)
        {
            var days = await db.FxRates.AsNoTracking()
                .Where(row => row.BaseCurrency == pair.BaseCurrency && row.QuoteCurrency == pair.QuoteCurrency
                    && row.AsOfDate >= window.From && row.AsOfDate <= window.To)
                .Select(row => row.AsOfDate)
                .ToListAsync();
            days.Order().ToList().ShouldBe(Days(window).ToList(), $"{pair.BaseCurrency}/{pair.QuoteCurrency} has a rate for each day");
        }
    }

    /// <summary>
    /// Market-data-on-demand R8: a series the run writes in full ends on the run day, the last weekday on or before it
    /// for a price, and the run day itself for a rate.
    /// </summary>
    internal static async Task Run_EndsEverySeriesWrittenInFull_OnTheRunDay()
    {
        var runDay = SeedWindow.StartingAt(DateTimeOffset.UtcNow).RunDay;
        var lastWeekday = runDay;
        while (lastWeekday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            lastWeekday = lastWeekday.AddDays(-1);
        }

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var instrument in await PricedDemoInstrumentsAsync(db))
        {
            var last = await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == instrument.Id)
                .OrderByDescending(row => row.AsOfDate)
                .Select(row => new { row.AsOfDate, row.Source })
                .FirstAsync();
            last.AsOfDate.ShouldBe(lastWeekday, $"{instrument.Symbol} ends on the run day");
            last.Source.ShouldBe(RichSeedMarket.Source);
        }

        var pairs = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate == OpeningDay)
            .Select(row => new { row.BaseCurrency, row.QuoteCurrency })
            .ToListAsync();
        foreach (var pair in pairs)
        {
            var last = await db.FxRates.AsNoTracking()
                .Where(row => row.BaseCurrency == pair.BaseCurrency && row.QuoteCurrency == pair.QuoteCurrency)
                .MaxAsync(row => row.AsOfDate);
            last.ShouldBe(runDay, $"{pair.BaseCurrency}/{pair.QuoteCurrency} ends on the run day");
        }
    }

    /// <summary>Stores a price of a priced demo instrument on a weekday of the window, before the run: 1.1 times its
    /// opening price plus a cent, a value the walk is unlikely to give, inside the 40 % the other checks hold.</summary>
    internal static async Task<(int InstrumentId, DateOnly Day, decimal Price)> StoreAPriceAsync()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);
        var day = Days(window).First(day => day.DayOfWeek == DayOfWeek.Wednesday && day > new DateOnly(2026, 4, 1));
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var instrumentId = (await PricedDemoInstrumentsAsync(db)).First().Id;
        var opening = await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.InstrumentId == instrumentId && row.AsOfDate == OpeningDay)
            .Select(row => row.Price)
            .SingleAsync();
        var price = decimal.Round(opening * 1.1m, 2) + 0.01m;
        db.InstrumentPrices.Add(new InstrumentPrice
        {
            InstrumentId = instrumentId,
            Price = price,
            AsOfDate = day,
            Source = "EODHD",
            FetchedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        return (instrumentId, day, price);
    }

    internal static async Task Run_KeepsAPriceAlreadyStored((int InstrumentId, DateOnly Day, decimal Price) stored)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.InstrumentPrices.AsNoTracking()
                .Where(row => row.InstrumentId == stored.InstrumentId && row.AsOfDate == stored.Day)
                .Select(row => row.Price)
                .ToListAsync())
            .ShouldBe([stored.Price]);
    }

    /// <summary>
    /// Rich-seed-outside-development R16: every price and rate the seed wrote carries the source Seed. TestSeed's rows,
    /// from 2026-01-01 to 2026-03-31, and the price stored before the run keep theirs. The price rows of the unit of the
    /// managed fund of R43 come from the valuation run and not from the seed (fund-units R26).
    /// </summary>
    internal static async Task Run_MarksEveryPriceAndRateItWrote_WithTheSourceSeed((int InstrumentId, DateOnly Day, decimal Price) stored)
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);
        var testSeedTo = new DateOnly(2026, 3, 31);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var prices = await db.InstrumentPrices.AsNoTracking()
            .Where(row => row.AsOfDate >= window.From && row.AsOfDate <= window.To
                && (row.AsOfDate < OpeningDay || row.AsOfDate > testSeedTo)
                && !(row.InstrumentId == stored.InstrumentId && row.AsOfDate == stored.Day)
                && !db.Instruments.Any(unit => unit.Id == row.InstrumentId && unit.ManagedFundId != null))
            .Select(row => row.Source)
            .ToListAsync();
        prices.ShouldNotBeEmpty();
        prices.ShouldAllBe(source => source == RichSeedMarket.Source);

        var rates = await db.FxRates.AsNoTracking()
            .Where(row => row.AsOfDate >= window.From && row.AsOfDate <= window.To
                && (row.AsOfDate < OpeningDay || row.AsOfDate > testSeedTo))
            .Select(row => row.Source)
            .ToListAsync();
        rates.ShouldNotBeEmpty();
        rates.ShouldAllBe(source => source == RichSeedMarket.Source);
    }

    private static IEnumerable<DateOnly> Days(SeedWindow window)
    {
        for (var day = window.From; day <= window.To; day = day.AddDays(1))
        {
            yield return day;
        }
    }

    /// <summary>The active demo instruments with a price on 2026-01-01, the day TestSeed writes the opening prices.</summary>
    private static Task<List<Instrument>> PricedDemoInstrumentsAsync(ApplicationDbContext db) =>
        db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                && db.InstrumentPrices.Any(price => price.InstrumentId == instrument.Id && price.AsOfDate == OpeningDay))
            .ToListAsync();
}
