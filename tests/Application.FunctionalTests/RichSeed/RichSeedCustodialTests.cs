using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.LedgerChecks;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R19–R21, R23: Custodial accounts with a past, past interest schedules, and a ledger that agrees.
[Parallelizable]
public class RichSeedCustodialTests : TestBase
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
    public async Task Run_OpensCustodialAccounts_InTheFirstHalfOfTheWindow()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        (await RunAsync()).ShouldBe(RichSeedResult.Seeded);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await RichCustodialAccountsAsync(db);
        accounts.Count.ShouldBe(Small.Count(RichSeedCustodial.BaseAccounts));
        accounts.Select(account => account.Currency).Distinct().Order().ShouldBe(["NZD", "USD"]);
        foreach (var account in accounts)
        {
            var opened = DateOnly.FromDateTime(account.Created.UtcDateTime);
            opened.ShouldBeGreaterThanOrEqualTo(window.From);
            opened.ShouldBeLessThanOrEqualTo(window.From.AddDays(182));
            account.DepositReference.ShouldNotBeNull();
            account.Status.ShouldBe(AccountStatus.Open);
        }
    }

    [Test]
    public async Task Run_GivesEachCustodialAccountAFundedHistoryInTheWindow()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await RichCustodialAccountsAsync(db);
        accounts.ShouldNotBeEmpty();
        foreach (var account in accounts)
        {
            var history = await db.Transactions.AsNoTracking()
                .Where(transaction =>
                    db.TransactionCashLegs.Any(leg => leg.TransactionId == transaction.Id && leg.AccountId == account.Id)
                    || db.TransactionSecurityLegs.Any(leg => leg.TransactionId == transaction.Id && leg.AccountId == account.Id))
                .OrderBy(transaction => transaction.BookedAt)
                .Select(transaction => new { transaction.Type, transaction.BookedAt, transaction.SourceKind })
                .ToListAsync();
            history.First().Type.ShouldBe(TransactionType.TransferIn);
            history.First().BookedAt.ShouldBe(account.Created);
            history.Count(item => item.Type == TransactionType.Buy).ShouldBeGreaterThanOrEqualTo(3);
            history.ShouldContain(item => item.Type == TransactionType.Sell);
            history.Where(item => item.SourceKind == TransactionSourceKind.Seed).ShouldAllBe(item =>
                DateOnly.FromDateTime(item.BookedAt.UtcDateTime) >= window.From
                && DateOnly.FromDateTime(item.BookedAt.UtcDateTime) <= window.To);
            // R30: the interest and advisory fee runs pay and collect at the time of the run.
            history.Where(item => item.SourceKind != TransactionSourceKind.Seed).ShouldAllBe(item =>
                item.SourceKind == TransactionSourceKind.InterestRun || item.SourceKind == TransactionSourceKind.AdvisoryFeeRun);
        }
    }

    [Test]
    public async Task Run_KeepsEachHoldingRowEqualToItsLegs()
    {
        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = (await RichCustodialAccountsAsync(db)).Select(account => account.Id).ToList();
        var legs = await db.TransactionSecurityLegs.AsNoTracking()
            .Where(leg => accounts.Contains(leg.AccountId))
            .GroupBy(leg => new { leg.AccountId, leg.InstrumentId })
            .Select(group => new { group.Key.AccountId, group.Key.InstrumentId, Quantity = group.Sum(leg => leg.Quantity), Cost = group.Sum(leg => leg.CostAmount) })
            .ToListAsync();
        legs.ShouldNotBeEmpty();
        foreach (var sum in legs.Where(sum => sum.Quantity != 0m))
        {
            var holding = await db.Holdings.AsNoTracking()
                .SingleAsync(row => row.AccountId == sum.AccountId && row.InstrumentId == sum.InstrumentId);
            holding.Quantity.ShouldBe(sum.Quantity);
            holding.CostAmount.ShouldBe(sum.Cost);
        }
    }

    [Test]
    public async Task Run_LeavesALedgerThatAgrees()
    {
        await RunAsync();

        Guid tenantAdmin;
        Guid tenant;
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            tenantAdmin = await db.DomainUsers.AsNoTracking()
                .Where(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail)
                .Select(person => person.PublicId)
                .SingleAsync();
            tenant = await db.Tenants.AsNoTracking()
                .Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(row => row.PublicId)
                .SingleAsync();
        }

        var check = await FunctionalTestSetup.WebApiServices.GetRequiredService<IRichSeedActor>()
            .SendAsync(tenantAdmin, new GetLedgerCheckQuery(tenant, null), CancellationToken.None);

        check.Agrees.ShouldBeTrue();
    }

    [Test]
    public async Task Run_StartsAnInterestScheduleOnTheFirstDayOfTheWindow_ForEachClientMoneyCurrency()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = await db.InterestRateSchedules.AsNoTracking()
            .Where(row => row.EffectiveFrom == window.From
                && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => row.Currency)
            .ToListAsync();
        first.Order().ShouldBe(["NZD", "USD"]);
    }

    private static Task<RichSeedResult> RunAsync() =>
        RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Small, CancellationToken.None);

    private static Task<List<Domain.Entities.Account>> RichCustodialAccountsAsync(ApplicationDbContext db) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.Custodial
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .ToListAsync();
}
