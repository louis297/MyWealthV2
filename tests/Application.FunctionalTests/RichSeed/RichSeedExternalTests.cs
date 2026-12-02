using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R14–R18: the External accounts and their history, created through the commands by each Adviser.
[Parallelizable]
public class RichSeedExternalTests : TestBase
{
    private static readonly RichSeedSettings Small = new(RichSeedSettings.DefaultSeed, 0.125m);

    [SetUp]
    public async Task SeedTheDemoFirm()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
        await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
    }

    [Test]
    public async Task Run_OpensThePlannedAccounts_AsTheirAdvisers()
    {
        var plan = await PlanAsync();

        (await RunAsync()).ShouldBe(RichSeedResult.Seeded);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var planned in plan.Accounts)
        {
            var rows = await db.Accounts.AsNoTracking()
                .Where(account => account.Name == planned.Name
                    && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email == planned.CustomerEmail))
                .ToListAsync();
            var row = rows.ShouldHaveSingleItem($"{planned.Name} of {planned.CustomerEmail}");
            row.Type.ShouldBe(planned.Type);
            row.Currency.ShouldBe(planned.Currency);
            row.CustodyMode.ShouldBe(CustodyMode.External);
            row.Status.ShouldBe(planned.Closed ? AccountStatus.Closed : AccountStatus.Open);
            var adviser = await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == planned.AdviserEmail);
            row.CreatedBy.ShouldBe(adviser.IdentityUserId);
        }
    }

    [Test]
    public async Task Run_CreatesOneTransactionPerPlannedEntry_AndTheReversals()
    {
        var plan = await PlanAsync();

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await RichAccountIdsAsync(db);
        var transactions = await db.Transactions.AsNoTracking()
            .Where(transaction =>
                db.TransactionCashLegs.Any(leg => leg.TransactionId == transaction.Id && accounts.Contains(leg.AccountId))
                || db.TransactionSecurityLegs.Any(leg => leg.TransactionId == transaction.Id && accounts.Contains(leg.AccountId)))
            .Select(transaction => new { transaction.Type, transaction.ReversedByTransactionId })
            .ToListAsync();
        transactions.Count(transaction => transaction.Type != TransactionType.Reversal).ShouldBe(plan.Entries.Count);
        transactions.Count(transaction => transaction.Type == TransactionType.Reversal).ShouldBe(plan.Reversed.Count);
        transactions.Count(transaction => transaction.ReversedByTransactionId != null).ShouldBe(plan.Reversed.Count);
    }

    [Test]
    public async Task Run_EachLateStockIn_CausesALedgerReplayOfItsHolding()
    {
        var plan = await PlanAsync();
        plan.Entries.Where(entry => entry.Late).ShouldNotBeEmpty();

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var entry in plan.Entries.Where(entry => entry.Late))
        {
            var account = plan.Accounts.Single(account => account.Key == entry.AccountKey);
            (await db.LedgerReplays.AsNoTracking()
                    .AnyAsync(replay => replay.Cause == LedgerReplayCause.Entry
                        && db.Accounts.Any(row => row.Id == replay.AccountId && row.Name == account.Name
                            && db.DomainUsers.Any(person => person.Id == row.CustomerId && person.Email == account.CustomerEmail))
                        && db.Instruments.Any(instrument => instrument.Id == replay.InstrumentId && instrument.Symbol == entry.Symbol)))
                .ShouldBeTrue($"a replay of {entry.Symbol} in {account.Name} of {account.CustomerEmail}");
        }
    }

    [Test]
    public async Task Run_TransactionsAreEnteredByTheAccountsAdviser()
    {
        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await RichAccountIdsAsync(db);
        var advisers = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Role == UserRole.Adviser)
            .Select(person => person.IdentityUserId)
            .ToListAsync();
        var writers = await db.Transactions.AsNoTracking()
            .Where(transaction => db.TransactionCashLegs.Any(leg => leg.TransactionId == transaction.Id && accounts.Contains(leg.AccountId)))
            .Select(transaction => transaction.CreatedBy)
            .Distinct()
            .ToListAsync();
        writers.ShouldNotBeEmpty();
        writers.ShouldAllBe(writer => advisers.Contains(writer!));
    }

    private static Task<RichSeedResult> RunAsync() =>
        RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Small, CancellationToken.None);

    /// <summary>The plan the run makes: the demo catalog with the opening prices TestSeed wrote.</summary>
    private static async Task<ExternalPlan> PlanAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var symbols = DemoCatalog.Instruments.Select(instrument => instrument.Symbol).ToList();
        var catalog = await db.Instruments.AsNoTracking()
            .Where(instrument => instrument.IsActive && symbols.Contains(instrument.Symbol)
                && db.Tenants.Any(tenant => tenant.Id == instrument.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(instrument => new
            {
                instrument.Symbol,
                instrument.QuoteCurrency,
                instrument.IssuerCountry,
                Opening = db.InstrumentPrices
                    .Where(price => price.InstrumentId == instrument.Id && price.AsOfDate == RichSeedMarket.OpeningDay)
                    .Select(price => price.Price)
                    .First()
            })
            .OrderBy(instrument => instrument.Symbol)
            .ToListAsync();
        return RichSeedExternal.Plan(
            Small,
            SeedWindow.StartingAt(DateTimeOffset.UtcNow),
            RichSeedPeople.Plan(Small),
            catalog.Select(item => new CatalogInstrument(item.Symbol, item.QuoteCurrency, item.IssuerCountry ?? "", item.Opening)).ToList());
    }

    private static Task<List<int>> RichAccountIdsAsync(ApplicationDbContext db) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.External
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .Select(account => account.Id)
            .ToListAsync();
}
