using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R26, R30: the period is closed, then three manual runs store the past days before the seed exits.
[Parallelizable]
public class RichSeedRunsTests : TestBase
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
    public async Task Run_ClosesThePeriod_WithTheNoteRichSeed_AsTheDemoTenantAdmin()
    {
        var runDay = DateOnly.FromDateTime(DateTime.UtcNow);

        (await RunAsync()).ShouldBe(RichSeedResult.Seeded);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var change = (await db.CloseDateChanges.AsNoTracking()
                .Where(row => db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
                .ToListAsync())
            .ShouldHaveSingleItem();
        change.ClosedThroughAfter.ShouldBe(RichSeedClose.CloseThrough(runDay));
        change.Note.ShouldBe("Rich seed");
        (await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Id == change.ChangedByUserId))
            .Email.ShouldBe(DevelopmentIdentitySeeder.TenantAdminEmail);
    }

    [Test]
    public async Task Run_StoresEveryPastDayOfEachRichCustodialAccount()
    {
        var lastFinalDay = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.Custodial
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .ToListAsync();
        accounts.ShouldNotBeEmpty();
        foreach (var account in accounts)
        {
            account.ValuedThrough.ShouldBe(lastFinalDay);
            account.AdvisoryFeeAccruedThrough.ShouldBe(lastFinalDay);
            account.InterestAccruedThrough.ShouldNotBeNull();
            account.InterestAccruedThrough.Value.ShouldBeGreaterThan(DateOnly.FromDateTime(account.Created.UtcDateTime));
            var opened = DateOnly.FromDateTime(account.Created.UtcDateTime);
            (await db.StoredValuations.AsNoTracking().CountAsync(row => row.AccountId == account.Id))
                .ShouldBe(lastFinalDay.DayNumber - opened.DayNumber + 1);
        }
    }

    [Test]
    public async Task Run_StoresTheClosedDaysOfTheRichExternalAccounts()
    {
        var closeThrough = RichSeedClose.CloseThrough(DateOnly.FromDateTime(DateTime.UtcNow));

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.StoredValuations.AsNoTracking()
                .Where(row => row.Date == closeThrough
                    && db.Accounts.Any(account => account.Id == row.AccountId && account.CustodyMode == CustodyMode.External
                        && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-"))))
                .CountAsync())
            .ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task Run_StartsEachRunOnce_AsTheDevelopmentSystemAdmin()
    {
        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var systemAdmin = await db.DomainUsers.AsNoTracking().SingleAsync(person => person.Email == DevelopmentIdentitySeeder.SystemAdminEmail);
        (await db.ValuationRuns.AsNoTracking().Where(run => run.Trigger == ValuationRunTrigger.Manual).Select(run => run.RanByUserId).ToListAsync())
            .ShouldBe([systemAdmin.Id]);
        (await db.InterestRuns.AsNoTracking().Where(run => run.RanByUserId != null).Select(run => run.RanByUserId).ToListAsync())
            .ShouldBe([systemAdmin.Id]);
        (await db.AdvisoryFeeRuns.AsNoTracking().Where(run => run.Trigger == AdvisoryFeeRunTrigger.Manual).Select(run => run.RanByUserId).ToListAsync())
            .ShouldBe([systemAdmin.Id]);
    }

    private static Task<RichSeedResult> RunAsync() =>
        RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Small, CancellationToken.None);
}
