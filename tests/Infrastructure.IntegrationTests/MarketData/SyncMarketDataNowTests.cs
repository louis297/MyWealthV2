using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Fx;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.MarketData;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.MarketData;
using Shouldly;

// The applied-schema database of SchemaDatabaseSetup is scoped to this namespace.
namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

// market-data-on-demand R10–R12: the market data sync command runs the code of the three jobs, in order, with fake
// sources and the real stores, and answers which pairs and symbols are current and its exit code.
[Parallelizable]
public class SyncMarketDataNowTests
{
    // A Monday; the history floor is ten days back, so the rate history asks from 2026-10-23 to 2026-11-01.
    private static readonly DateTimeOffset Now = new(2026, 11, 2, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);
    private static readonly DateOnly Floor = Today.AddDays(-10);
    private static readonly string[] Currencies = ["JPY", "NZD", "USD"];

    [Test]
    public async Task RunsTheRatesThenTheRateHistoryThenThePrices_AndAllIsCurrent()
    {
        await using var world = await World.CreateAsync();
        var calls = new List<string>();

        var result = await world.Sync(new FakeRates(calls), new FakePrices(calls)).RunAsync();

        calls.Select(call => call.Split(':')[0]).Distinct().ShouldBe(["latest", "range", "bars"]);
        calls.Where(call => call.StartsWith("bars:")).ShouldBe(["bars:7203", "bars:AAPL", "bars:VTI"]);
        result.ShouldBe(result with { CurrentPairs = 6, Pairs = 6, CurrentSymbols = 3, Symbols = 3, RatePartFailed = false });
        result.NoCurrentPrice.ShouldBeEmpty();
        result.ExitCode.ShouldBe(0);
    }

    [Test]
    public async Task AFailedRateHistoryBase_DoesNotStopThePrices_AndTheExitCodeIs1()
    {
        await using var world = await World.CreateAsync();
        var calls = new List<string>();

        var result = await world.Sync(new FakeRates(calls, failingRangeBase: "NZD"), new FakePrices(calls)).RunAsync();

        calls.ShouldContain("bars:VTI");
        result.RatePartFailed.ShouldBeTrue();
        result.CurrentSymbols.ShouldBe(3);
        result.ExitCode.ShouldBe(1);
        (await world.PriceDaysAsync("VTI")).ShouldContain(Today.AddDays(-3));
    }

    [Test]
    public async Task NoSymbolCurrent_GivesExitCode1_AndASeedRowDoesNotCount()
    {
        await using var world = await World.CreateAsync();
        await world.StorePriceAsync("VTI", Today, RichSeedMarket.Source);
        var calls = new List<string>();

        var result = await world.Sync(new FakeRates(calls), new FakePrices(calls, rejected: ["7203", "AAPL", "VTI"])).RunAsync();

        result.CurrentPairs.ShouldBe(6);
        result.CurrentSymbols.ShouldBe(0);
        result.Symbols.ShouldBe(3);
        result.NoCurrentPrice.ShouldBe(["7203", "AAPL", "VTI"]);
        result.RatePartFailed.ShouldBeFalse();
        result.ExitCode.ShouldBe(1);
    }

    [Test]
    public async Task SomeSymbolsRejected_GivesExitCode0_AndNamesThem()
    {
        await using var world = await World.CreateAsync();
        var calls = new List<string>();

        var result = await world.Sync(new FakeRates(calls), new FakePrices(calls, rejected: ["7203"])).RunAsync();

        result.CurrentSymbols.ShouldBe(2);
        result.Symbols.ShouldBe(3);
        result.NoCurrentPrice.ShouldBe(["7203"]);
        result.ExitCode.ShouldBe(0);
    }

    // R10, market-data-history R4: the command is bound by the final rule as a job is.
    [Test]
    public async Task AFinalRow_IsLeftAsItIs()
    {
        await using var world = await World.CreateAsync();
        var finalDay = Today.AddDays(-3);
        await world.StoreRateAsync("USD", "NZD", 1.5m, finalDay);
        await world.StorePriceAsync("VTI", finalDay, "EODHD", 250m);

        await world.Sync(new FakeRates([]), new FakePrices([])).RunAsync();

        // The days that are not final are stored, the final ones are left as they are.
        (await world.RateAsync("USD", "NZD", Today.AddDays(-1))).ShouldBe(1.9m);
        (await world.PriceAsync("VTI", Today)).ShouldBe(300m);
        (await world.RateAsync("USD", "NZD", finalDay)).ShouldBe(1.5m);
        (await world.PriceAsync("VTI", finalDay)).ShouldBe(250m);
    }

    /// <summary>
    /// Two tenants' instruments, VTI and AAPL in USD and 7203 in JPY, and a simulated one a market data connection
    /// serves; three active currencies, so six directed pairs.
    /// </summary>
    private sealed class World : IAsyncDisposable
    {
        private readonly ApplicationDbContext db;
        private readonly Tenant tenantA;
        private readonly Tenant tenantB;
        private readonly Dictionary<string, Instrument> instruments;

        private World(ApplicationDbContext db, Tenant tenantA, Tenant tenantB, Dictionary<string, Instrument> instruments)
        {
            this.db = db;
            this.tenantA = tenantA;
            this.tenantB = tenantB;
            this.instruments = instruments;
        }

        public static async Task<World> CreateAsync()
        {
            var db = Open();
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [FxRates]");
            var (a, b) = await TwoTenantFixture.InsertAsync(db);
            var instruments = new Dictionary<string, Instrument>
            {
                ["VTI"] = await AddInstrumentAsync(db, a, "VTI", "USD"),
                ["VTI-B"] = await AddInstrumentAsync(db, b, "VTI", "USD"),
                ["AAPL"] = await AddInstrumentAsync(db, a, "AAPL", "USD"),
                ["7203"] = await AddInstrumentAsync(db, a, "7203", "JPY"),
                ["ACME.SIM"] = await AddInstrumentAsync(db, a, "ACME.SIM", "USD")
            };
            return new World(db, a, b, instruments);
        }

        public SyncMarketDataNow Sync(IFxRateSource rates, IInstrumentPriceSource prices)
        {
            var time = new FixedTime(Now);
            var currencies = new FixedCurrencies(Currencies);
            var catalog = new FixedInstruments(instruments.Values
                .Select(instrument => new ActiveInstrument(instrument.Id, instrument.Symbol, instrument.QuoteCurrency))
                .ToArray());
            var history = new MarketDataHistorySettings(Floor);
            var connections = new MarketDataConnections([new MarketDataConnection("simulator", "Simulator", ".SIM")]);
            var fxStore = new FxRateStore(db, time);
            var priceStore = new InstrumentPriceStore(db, time);
            return new SyncMarketDataNow(
                new FxRateSyncJob(currencies, rates, fxStore, time, Silent<FxRateSyncJob>()),
                new FxRateHistorySyncJob(currencies, rates, fxStore, history, time, Silent<FxRateHistorySyncJob>()),
                new InstrumentPriceSyncJob(catalog, prices, priceStore, connections, history, time, TimeSpan.Zero, Silent<InstrumentPriceSyncJob>()),
                currencies,
                catalog,
                connections,
                new MarketDataCoverage(db),
                time,
                Silent<SyncMarketDataNow>());
        }

        public async Task StorePriceAsync(string key, DateOnly day, string source, decimal price = 100m)
        {
            db.InstrumentPrices.Add(new InstrumentPrice
            {
                InstrumentId = instruments[key].Id, Price = price, AsOfDate = day, Source = source, FetchedAt = Now.AddDays(-10)
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        public async Task StoreRateAsync(string baseCurrency, string quote, decimal rate, DateOnly day)
        {
            db.FxRates.Add(new FxRate
            {
                BaseCurrency = baseCurrency, QuoteCurrency = quote, Rate = rate, AsOfDate = day, Source = "Frankfurter",
                FetchedAt = Now.AddDays(-10)
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        public Task<List<DateOnly>> PriceDaysAsync(string key) =>
            db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == instruments[key].Id).Select(row => row.AsOfDate).ToListAsync();

        public Task<decimal?> PriceAsync(string key, DateOnly day) =>
            db.InstrumentPrices.AsNoTracking().Where(row => row.InstrumentId == instruments[key].Id && row.AsOfDate == day)
                .Select(row => (decimal?)row.Price).SingleOrDefaultAsync();

        public Task<decimal?> RateAsync(string baseCurrency, string quote, DateOnly day) =>
            db.FxRates.AsNoTracking().Where(row => row.BaseCurrency == baseCurrency && row.QuoteCurrency == quote && row.AsOfDate == day)
                .Select(row => (decimal?)row.Rate).SingleOrDefaultAsync();

        public async ValueTask DisposeAsync()
        {
            db.ChangeTracker.Clear();
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [FxRates]");
            await db.Database.ExecuteSqlRawAsync(
                """
                DELETE FROM [InstrumentPrices]
                WHERE [InstrumentId] IN (SELECT [Id] FROM [Instruments] WHERE [TenantId] IN ({0}, {1}))
                """,
                tenantA.Id,
                tenantB.Id);
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [Instruments] WHERE [TenantId] IN ({0}, {1})", tenantA.Id, tenantB.Id);
            await db.Database.ExecuteSqlRawAsync("DELETE FROM [TenantRecordKeepingSettings] WHERE [TenantId] IN ({0}, {1}); DELETE FROM [TenantMonitoringSettings] WHERE [TenantId] IN ({0}, {1}); DELETE FROM [MonitoringCheckStates] WHERE [TenantId] IN ({0}, {1}); DELETE FROM [TenantRiskRatings] WHERE [TenantId] IN ({0}, {1}); DELETE FROM [Tenants] WHERE [Id] IN ({0}, {1})", tenantA.Id, tenantB.Id);
            await db.DisposeAsync();
        }

        private static async Task<Instrument> AddInstrumentAsync(ApplicationDbContext db, Tenant tenant, string symbol, string quote)
        {
            var instrument = Instrument.Create(tenant.Id, symbol, symbol, Currency.Create(quote, quote, 2));
            instrument.CreatedBy = "test";
            db.Instruments.Add(instrument);
            await db.SaveChangesAsync();
            return instrument;
        }

        private static ApplicationDbContext Open() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(SchemaDatabaseSetup.ConnectionString).Options);
    }

    /// <summary>
    /// The latest rates on today, and the rate history of every day it is asked for, at 2.0 (1.9 for USD/NZD, so a
    /// final row that is left as it is can be told apart). A failing base throws on its range call.
    /// </summary>
    private sealed class FakeRates(List<string> calls, string? failingRangeBase = null) : IFxRateSource
    {
        public Task<IReadOnlyList<FxRateQuote>> GetLatestAsync(
            string baseCurrency, IReadOnlyList<string> quotes, CancellationToken cancellationToken = default)
        {
            calls.Add($"latest:{baseCurrency}");
            return Task.FromResult<IReadOnlyList<FxRateQuote>>(
                quotes.Select(quote => new FxRateQuote(baseCurrency, quote, Rate(baseCurrency, quote), Today)).ToList());
        }

        public Task<IReadOnlyList<FxRateQuote>> GetRangeAsync(
            string baseCurrency, IReadOnlyList<string> quotes, DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
        {
            calls.Add($"range:{baseCurrency}");
            if (baseCurrency == failingRangeBase)
            {
                throw new HttpRequestException("The source is down.");
            }

            var rows = new List<FxRateQuote>();
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                rows.AddRange(quotes.Select(quote => new FxRateQuote(baseCurrency, quote, Rate(baseCurrency, quote), day)));
            }

            return Task.FromResult<IReadOnlyList<FxRateQuote>>(rows);
        }

        private static decimal Rate(string baseCurrency, string quote) => baseCurrency == "USD" && quote == "NZD" ? 1.9m : 2.0m;
    }

    /// <summary>The bars of the last five days at 300, or none for a rejected symbol.</summary>
    private sealed class FakePrices(List<string> calls, params string[] rejected) : IInstrumentPriceSource
    {
        public Task<SourcedInstrumentBars?> GetBarsAsync(
            string symbol, string quoteCurrency, DateOnly? from = null, CancellationToken cancellationToken = default)
        {
            calls.Add($"bars:{symbol}");
            if (rejected.Contains(symbol))
            {
                return Task.FromResult<SourcedInstrumentBars?>(null);
            }

            var bars = Enumerable.Range(0, 5).Select(offset => new SourcedPriceBar(Today.AddDays(-offset), 300m)).ToList();
            return Task.FromResult<SourcedInstrumentBars?>(new SourcedInstrumentBars(quoteCurrency, bars));
        }
    }

    private sealed class FixedInstruments(params ActiveInstrument[] instruments) : IActiveInstrumentCatalog
    {
        public Task<IReadOnlyList<ActiveInstrument>> ListActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ActiveInstrument>>(instruments);
    }

    private sealed class FixedCurrencies(params string[] codes) : ICurrencyCatalog
    {
        public Currency? TryGet(string code) =>
            codes.Contains(code, StringComparer.OrdinalIgnoreCase) ? Currency.Create(code, code, 2) : null;

        public IReadOnlyList<Currency> List(bool enabledOnly = false) => codes.Select(code => Currency.Create(code, code, 2)).ToList();

        public bool IsActive(string code) => codes.Contains(code, StringComparer.OrdinalIgnoreCase);

        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FixedTime(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static ILogger<T> Silent<T>() => Microsoft.Extensions.Logging.Abstractions.NullLogger<T>.Instance;
}
