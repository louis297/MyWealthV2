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
internal static class RichSeedCustodialChecks
{
    private static RichSeedSettings Small => RichSeedWholeRunTests.Settings;

    internal static async Task Run_OpensCustodialAccounts_InTheFirstHalfOfTheWindow()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await RichCustodialAccountsAsync(db);
        accounts.Count.ShouldBe(RichSeedCustodial.AccountCount(Small));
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

    internal static async Task Run_GivesEachCustodialAccountAFundedHistoryInTheWindow()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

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
            // R30: the interest and advisory fee runs pay and collect at the time of the run; R24: an approved
            // adjustment posts when it is approved.
            history.Where(item => item.SourceKind != TransactionSourceKind.Seed).ShouldAllBe(item =>
                item.SourceKind == TransactionSourceKind.InterestRun || item.SourceKind == TransactionSourceKind.AdvisoryFeeRun
                || item.SourceKind == TransactionSourceKind.AdjustmentRequest);
        }
    }

    internal static async Task Run_KeepsEachHoldingRowEqualToItsLegs()
    {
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

    internal static async Task Run_LeavesALedgerThatAgrees()
    {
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

    internal static async Task Run_StartsAnInterestScheduleOnTheFirstDayOfTheWindow_ForEachClientMoneyCurrency()
    {
        var window = SeedWindow.StartingAt(DateTimeOffset.UtcNow);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var first = await db.InterestRateSchedules.AsNoTracking()
            .Where(row => row.EffectiveFrom == window.From
                && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => row.Currency)
            .ToListAsync();
        first.Order().ShouldBe(["NZD", "USD"]);
    }

    private static Task<List<Domain.Entities.Account>> RichCustodialAccountsAsync(ApplicationDbContext db) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.Custodial && account.Name.StartsWith("Managed ")
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .ToListAsync();
}
