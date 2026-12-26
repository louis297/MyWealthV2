using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.Valuations.Runs;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>The state the tests of a unit need and no route makes (docs/features/fund-units.md §10).</summary>
internal static class FundUnitDb
{
    /// <summary>A fund of the Tenant with its unit, written straight to the database. The symbol is not checked: a unit may
    /// have the suffix of a connection that was configured after it was set up.</summary>
    public static async Task<Instrument> InsertAsync(int tenantId, string symbol = "NBF", string currency = "USD")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var fund = ManagedFund.Open(
            tenantId, $"{symbol} Fund", await db.Set<Currency>().SingleAsync(row => row.Code == currency), today, null, null, today);
        fund.CreatedBy = "test";
        db.ManagedFunds.Add(fund);
        await db.SaveChangesAsync();
        fund.SetUpUnit(1m, UnitPricingTerms.Starting.PriceDecimals);
        var unit = Instrument.CreateUnit(fund, symbol, TaxYear.Of(DateTimeOffset.UtcNow));
        var settings = UnitPricingSettings.First(fund, UnitPricingTerms.Starting);
        unit.CreatedBy = settings.CreatedBy = "test";
        foreach (var treatment in unit.FifTreatments)
        {
            treatment.CreatedBy = "test";
        }

        db.Instruments.Add(unit);
        db.UnitPricingSettings.Add(settings);
        await db.SaveChangesAsync();
        return unit;
    }

    /// <summary>Units issued to an Account, on a line of the register and, unless <paramref name="holding"/> is false, as a
    /// holding of the Account, as MF4 will write them together.</summary>
    public static async Task IssueAsync(Guid fundId, Guid accountId, DateOnly day, decimal units, bool holding = true)
    {
        await AddLineAsync(UnitRegisterLine.Issue, UnitRegisterLineReason.Application, fundId, accountId, day, units);
        if (holding)
        {
            await HoldAsync(fundId, accountId, day, units);
        }
    }

    /// <summary>Units of an Account cancelled, on a line of the register only.</summary>
    public static Task CancelAsync(Guid fundId, Guid accountId, DateOnly day, decimal units) =>
        AddLineAsync(UnitRegisterLine.Cancel, UnitRegisterLineReason.Redemption, fundId, accountId, day, units);

    private static async Task AddLineAsync(
        Func<ManagedFund, Account, DateOnly, decimal, UnitPricingSettings, DateOnly?, IReadOnlyCollection<UnitRegisterLine>, UnitRegisterSource, DateTimeOffset, UnitRegisterLine> line,
        UnitRegisterLineReason reason, Guid fundId, Guid accountId, DateOnly day, decimal units)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().SingleAsync(row => row.PublicId == fundId);
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var settings = await db.UnitPricingSettings.IgnoreQueryFilters().Where(row => row.ManagedFundId == fund.Id).ToListAsync();
        var latest = await db.UnitPrices.IgnoreQueryFilters().Where(row => row.ManagedFundId == fund.Id).MaxAsync(row => (DateOnly?)row.Date);
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == fund.Id && row.AccountId == account.Id).ToListAsync();
        // The columns of the source come with the script of fund-dealing, so nothing has to exist behind it yet.
        db.UnitRegisterLines.Add(line(
            fund, account, day, units, UnitPricingSettings.On(settings, day), latest, lines, new UnitRegisterSource(reason, 1, 1),
            DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
    }

    /// <summary>A holding of units with no line of the register.</summary>
    public static async Task HoldAsync(Guid fundId, Guid accountId, DateOnly day, decimal units) =>
        await PostedBeforeTheEntryCheck.InsertSecurityAsync(
            accountId, "StockIn", (await UnitAsync(fundId)).PublicId, units, FundValuationDb.At(day, 12).ToString("o"), cost: units);

    public static Task<Instrument> UnitAsync(Guid fundId) =>
        ReadAsync(fundId, (db, id) => db.Instruments.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.ManagedFundId == id));

    /// <summary>The unit prices of the fund, by day.</summary>
    public static Task<List<UnitPrice>> PricesAsync(Guid fundId) =>
        ReadAsync(fundId, (db, id) => db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.ManagedFundId == id).OrderBy(row => row.Date).ToListAsync());

    /// <summary>The price rows of the unit Instrument, by day.</summary>
    public static Task<List<InstrumentPrice>> PriceRowsAsync(Guid fundId) =>
        ReadAsync(fundId, (db, id) => db.InstrumentPrices.AsNoTracking()
            .Where(row => db.Instruments.IgnoreQueryFilters().Any(unit => unit.Id == row.InstrumentId && unit.ManagedFundId == id))
            .OrderBy(row => row.AsOfDate).ToListAsync());

    public static Task<DateOnly?> PricedThroughAsync(Guid fundId) =>
        ReadAsync(fundId, (db, id) => db.ManagedFunds.IgnoreQueryFilters().Where(row => row.Id == id).Select(row => row.PricedThrough).SingleAsync());

    /// <summary>Moves a pending row of pricing settings into the past, which no route does.</summary>
    public static async Task SetEffectiveFromAsync(Guid settingsId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [UnitPricingSettings] SET [EffectiveFrom] = {day} WHERE [PublicId] = {settingsId}");
    }

    /// <summary>A run in which the write of the unit price of <paramref name="day"/> fails (R38).</summary>
    public static async Task<ValuationRun> RunFailingAsync(int tenantId, DateOnly throughDate, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.SavingChanges += (_, _) =>
        {
            if (db.ChangeTracker.Entries<UnitPrice>().Any(entry => entry.State == EntityState.Added && entry.Entity.Date == day))
            {
                throw new InvalidOperationException($"The unit price of {day} failed on purpose.");
            }
        };
        return await scope.ServiceProvider.GetRequiredService<IRunValuations>()
            .RunAsync(tenantId, throughDate, ValuationRunTrigger.Scheduled, null, CancellationToken.None);
    }

    private static async Task<T> ReadAsync<T>(Guid fundId, Func<ApplicationDbContext, int, Task<T>> read)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await read(db, await db.ManagedFunds.IgnoreQueryFilters().Where(row => row.PublicId == fundId).Select(row => row.Id).SingleAsync());
    }
}
