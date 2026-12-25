using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FunctionalTests.PeriodClose;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

/// <summary>
/// Market-data-on-demand R1, R5–R7: a run of the rich seed on a seeded database tops up the seed-fed series. The database
/// is what a full run ten days ago leaves for the prices and rates: the market step of the rich seed run with the seed
/// window of that day, and the marker. A whole run under a moved clock is not possible here, because the services of the
/// seed read the platform clock.
/// </summary>
[Parallelizable]
public class RichSeedTopUpTests : TestBase
{
    private static readonly RichSeedSettings Settings = RichSeedWholeRunTests.Settings;

    private static DateOnly RunDay => DateOnly.FromDateTime(DateTimeOffset.UtcNow.UtcDateTime);

    private static DateOnly EarlierRunDay => RunDay.AddDays(-10);

    [SetUp]
    public async Task SeedTenDaysAgo()
    {
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
            await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
        }

        await RichSeedMarketStep.RunAsync(FunctionalTestSetup.WebApiServices, Settings, new SeedWindow(EarlierRunDay), CancellationToken.None);
        var demo = await DemoTenantIdAsync();
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 1", RichSeedRunner.MarkerEmail, DevelopmentIdentitySeeder.AdviserPassword, demo);
    }

    [Test]
    public async Task ASecondRun_ContinuesEverySeedFedSeriesThroughTheRunDay_AndATopUpOnTheSameDayWritesNothing()
    {
        var expectedPrices = await SeedFedPriceSeriesAsync();
        var expectedPairs = await SeedFedPairsAsync();
        expectedPrices.ShouldNotBeEmpty();
        expectedPairs.ShouldNotBeEmpty();
        var weekdays = Days(EarlierRunDay.AddDays(1), RunDay).Count(RichSeedMarket.IsWeekday);
        var days = Days(EarlierRunDay.AddDays(1), RunDay).Count;
        var others = await OtherCountsAsync();
        var logs = new CapturedLogs(FunctionalTestSetup.WebApiServices);
        var started = DateTimeOffset.UtcNow;

        (await RichSeedRunner.RunAsync(logs.Services, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);
        var ended = DateTimeOffset.UtcNow;

        // R3, R5: every day after the latest row through the run day, weekdays for a price, with the source Seed and the
        // time of the run.
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var prices = await db.InstrumentPrices.AsNoTracking()
                .Where(row => expectedPrices.Contains(row.InstrumentId) && row.AsOfDate > EarlierRunDay)
                .ToListAsync();
            prices.Count.ShouldBe(expectedPrices.Count * weekdays);
            prices.ShouldAllBe(row => row.Source == RichSeedMarket.Source && row.FetchedAt >= started && row.FetchedAt <= ended);
            prices.Select(row => row.AsOfDate).ShouldAllBe(day => RichSeedMarket.IsWeekday(day) && day <= RunDay);

            var rates = (await db.FxRates.AsNoTracking().Where(row => row.AsOfDate > EarlierRunDay).ToListAsync())
                .Where(row => expectedPairs.Contains($"{row.BaseCurrency.Trim()}|{row.QuoteCurrency.Trim()}"))
                .ToList();
            rates.Count.ShouldBe(expectedPairs.Count * days);
            rates.ShouldAllBe(row => row.Source == RichSeedMarket.Source && row.FetchedAt >= started && row.FetchedAt <= ended);
            rates.Max(row => row.AsOfDate).ShouldBe(RunDay);
        }

        // R1: nothing else is written.
        (await OtherCountsAsync()).ShouldBe(others);

        // R7: the log line.
        logs.Lines.ShouldContain(
            $"Rich seed: already seeded. Top-up: {expectedPrices.Count} price series, {expectedPrices.Count * weekdays} rows; "
            + $"{expectedPairs.Count} rate series, {expectedPairs.Count * days} rows");

        // R7: a second top-up on the same day writes nothing and logs four zeros.
        var counts = await MarketCountsAsync();
        var again = new CapturedLogs(FunctionalTestSetup.WebApiServices);
        (await RichSeedRunner.RunAsync(again.Services, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);
        (await MarketCountsAsync()).ShouldBe(counts);
        again.Lines.ShouldContain("Rich seed: already seeded. Top-up: 0 price series, 0 rows; 0 rate series, 0 rows");
    }

    // R4: a series whose latest row a job wrote gets no row, however old that row is.
    [Test]
    public async Task ASeriesWithALaterRowOfAnotherSource_IsUntouched()
    {
        var aapl = await DemoInstrumentIdAsync("AAPL");
        var real = RunDay.AddDays(-7);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.InstrumentPrices.Add(new InstrumentPrice
            {
                InstrumentId = aapl, Price = 190m, AsOfDate = real, Source = "EODHD", FetchedAt = DateTimeOffset.UtcNow
            });
            db.FxRates.Add(new FxRate
            {
                BaseCurrency = "USD", QuoteCurrency = "NZD", Rate = 1.7m, AsOfDate = real, Source = "Frankfurter",
                FetchedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        (await RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);

        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == aapl).MaxAsync(row => row.AsOfDate)).ShouldBe(real);
            (await db.FxRates.AsNoTracking().Where(row => row.BaseCurrency == "USD" && row.QuoteCurrency == "NZD").MaxAsync(row => row.AsOfDate))
                .ShouldBe(real);
            // Another series is still topped up.
            var vti = await DemoInstrumentIdAsync("VTI");
            (await db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == vti).MaxAsync(row => row.AsOfDate))
                .ShouldBe(LastWeekdayOnOrBefore(RunDay));
        }
    }

    // Fund-units R7: only the platform prices a unit, so the top-up continues no series of one.
    [Test]
    public async Task TheTopUp_WritesNoRowOfAUnitOfAManagedFund()
    {
        var unit = await UnitWithARowAsync(EarlierRunDay, RichSeedMarket.Source);

        (await RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);

        (await DaysOfAsync(unit)).ShouldBe([EarlierRunDay]);
    }

    // Fund-units R7: nor does the market step continue the prices of a unit backwards.
    [Test]
    public async Task TheMarketStep_WritesNoRowOfAUnitOfAManagedFund()
    {
        var unit = await UnitWithARowAsync(RunDay.AddDays(-3), "UnitPrice");

        await RichSeedMarketStep.RunAsync(FunctionalTestSetup.WebApiServices, Settings, new SeedWindow(RunDay), CancellationToken.None);

        (await DaysOfAsync(unit)).ShouldBe([RunDay.AddDays(-3)]);
    }

    private static async Task<int> UnitWithARowAsync(DateOnly day, string source)
    {
        var unit = await ManagedFunds.FundUnitDb.InsertAsync(await DemoTenantIdAsync());
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.InstrumentPrices.Add(
            new InstrumentPrice { InstrumentId = unit.Id, Price = 1m, AsOfDate = day, Source = source, FetchedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return unit.Id;
    }

    private static async Task<List<DateOnly>> DaysOfAsync(int instrumentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == instrumentId)
            .OrderBy(row => row.AsOfDate).Select(row => row.AsOfDate).ToListAsync();
    }

    // Story 1, orders R10: a rebalance of the demo Custodial account in "Demo Growth", refused for a stale price, is
    // accepted after the top-up.
    [Test]
    public async Task ARebalanceRefusedForAStalePriceBeforeTheTopUp_IsAcceptedAfterIt()
    {
        var (adviser, accountId) = await DemoCustodialAsync();

        var refused = await RebalanceHttp.ProposeAsync(adviser, accountId);
        (await RebalanceHttp.CodeAsync(refused)).ShouldBe("stale_price");

        (await RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);

        var accepted = await RebalanceHttp.ProposeAsync(adviser, accountId);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
    }

    // R5, closed-day-market-data R4, R5: a row the top-up dates in a closed day is late for it, so the closed day reads
    // what it was closed with.
    [Test]
    public async Task ARowDatedInAClosedDay_DoesNotChangeTheReadOfThatDay()
    {
        var closedDay = LastWeekdayOnOrBefore(RunDay.AddDays(-3));
        var tenantAdmin = await TokenOfAsync(DevelopmentIdentitySeeder.TenantAdminEmail);
        await PeriodCloseHttp.CloseAsync(tenantAdmin, closedDay.ToString("yyyy-MM-dd"));
        var vti = await DemoInstrumentIdAsync("VTI");
        var before = await ClosedDayPriceAsync(vti, closedDay);
        before.ShouldNotBeNull();
        before.AsOfDate.ShouldBeLessThanOrEqualTo(EarlierRunDay);

        (await RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Settings, CancellationToken.None))
            .ShouldBe(RichSeedResult.AlreadySeeded);

        (await ClosedDayPriceAsync(vti, closedDay)).ShouldBe(before);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var market = scope.ServiceProvider.GetRequiredService<IMarketData>();
        market.TryGetPriceDetail(vti, AtEndOf(closedDay))!.AsOfDate.ShouldBe(closedDay, "the top-up wrote a row for the closed day");
    }

    private static async Task<InstrumentPriceReading?> ClosedDayPriceAsync(int instrumentId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var cut = await ClosedDayCut.ReadAsync(db, await DemoTenantIdAsync(), CancellationToken.None);
        var storedBefore = cut.StoredBefore(day);
        storedBefore.ShouldNotBeNull();
        return scope.ServiceProvider.GetRequiredService<IMarketData>().TryGetPriceDetail(instrumentId, AtEndOf(day), storedBefore);
    }

    private static DateTimeOffset AtEndOf(DateOnly day) => new(day.ToDateTime(new TimeOnly(23, 59)), TimeSpan.Zero);

    /// <summary>The active instruments of tenant demo whose latest price has the source Seed.</summary>
    private static async Task<List<int>> SeedFedPriceSeriesAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await DemoTenantIdAsync();
        return await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.TenantId == demo && instrument.IsActive)
            .Where(instrument => db.InstrumentPrices
                .Where(price => price.InstrumentId == instrument.Id)
                .OrderByDescending(price => price.AsOfDate)
                .Select(price => price.Source)
                .FirstOrDefault() == RichSeedMarket.Source)
            .Select(instrument => instrument.Id)
            .ToListAsync();
    }

    /// <summary>The directed pairs whose latest rate has the source Seed.</summary>
    private static async Task<List<string>> SeedFedPairsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.FxRates.AsNoTracking().Select(row => new { row.BaseCurrency, row.QuoteCurrency, row.AsOfDate, row.Source }).ToListAsync();
        return rows.GroupBy(row => $"{row.BaseCurrency.Trim()}|{row.QuoteCurrency.Trim()}")
            .Where(series => series.MaxBy(row => row.AsOfDate)!.Source == RichSeedMarket.Source)
            .Select(series => series.Key)
            .ToList();
    }

    private static async Task<(int Prices, int Rates)> MarketCountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.InstrumentPrices.CountAsync(), await db.FxRates.CountAsync());
    }

    private static async Task<(int People, int Accounts, int Transactions, int Orders, int Holdings, int Closes)> OtherCountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.DomainUsers.IgnoreQueryFilters().CountAsync(), await db.Accounts.IgnoreQueryFilters().CountAsync(),
            await db.Transactions.IgnoreQueryFilters().CountAsync(), await db.Orders.IgnoreQueryFilters().CountAsync(),
            await db.Holdings.IgnoreQueryFilters().CountAsync(), await db.CloseDateChanges.IgnoreQueryFilters().CountAsync());
    }

    private static async Task<(string AdviserToken, Guid AccountId)> DemoCustodialAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await DemoTenantIdAsync();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.TenantId == demo && row.Name == "Demo custodial brokerage");
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == account.CustomerId);
        var adviser = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == customer.AdviserId);
        return ((await IssueAccessTokenAsync(adviser)).AccessToken, account.PublicId);
    }

    private static async Task<string> TokenOfAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await DemoTenantIdAsync();
        var person = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.TenantId == demo && row.Email == email);
        return (await IssueAccessTokenAsync(person)).AccessToken;
    }

    private static async Task<int> DemoTenantIdAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Tenants.AsNoTracking().Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode).Select(row => row.Id).SingleAsync();
    }

    private static async Task<int> DemoInstrumentIdAsync(string symbol)
    {
        var demo = await DemoTenantIdAsync();
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == demo && row.Symbol == symbol).Select(row => row.Id).SingleAsync();
    }

    private static DateOnly LastWeekdayOnOrBefore(DateOnly day)
    {
        while (!RichSeedMarket.IsWeekday(day))
        {
            day = day.AddDays(-1);
        }

        return day;
    }

    private static List<DateOnly> Days(DateOnly from, DateOnly to)
    {
        var days = new List<DateOnly>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            days.Add(day);
        }

        return days;
    }
}
