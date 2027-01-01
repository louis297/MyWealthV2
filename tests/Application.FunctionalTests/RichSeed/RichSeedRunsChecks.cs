using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R26, R30: the valuation runs, the close of the period, and three more manual runs store the past days before the seed
// exits.
internal static class RichSeedRunsChecks
{
    private static RichSeedSettings Small => RichSeedWholeRunTests.Settings;

    internal static async Task Run_ClosesThePeriod_WithTheNoteRichSeed_AsTheDemoTenantAdmin()
    {
        var runDay = DateOnly.FromDateTime(DateTime.UtcNow);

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

    internal static async Task Run_StoresEveryPastDayOfEachRichCustodialAccount()
    {
        var lastFinalDay = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var accounts = await db.Accounts.AsNoTracking()
            .Where(account => account.CustodyMode == CustodyMode.Custodial && account.Name.StartsWith("Managed ")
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

    internal static async Task Run_StoresTheClosedDaysOfTheRichExternalAccounts()
    {
        var closeThrough = RichSeedClose.CloseThrough(DateOnly.FromDateTime(DateTime.UtcNow));

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.StoredValuations.AsNoTracking()
                .Where(row => row.Date == closeThrough
                    && db.Accounts.Any(account => account.Id == row.AccountId && account.CustodyMode == CustodyMode.External
                        && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-"))))
                .CountAsync())
            .ShouldBeGreaterThan(0);
    }

    /// <summary>Rich-seed-outside-development R10: in Development the Development SystemAdmin, on the VPS the bootstrap one.
    /// Rich-demo-seed R30, rich-seed-fund-tax R12: a valuation run for each quarter end of the past of the managed fund and one through the
    /// last final day before the close, and one after it for the closed days of the External accounts.</summary>
    internal static async Task Run_StartsAValuationRunForEachQuarterEndAndTwoThroughTheLastFinalDay_AndTheOtherRunsOnce_AsTheSystemAdmin(string systemAdminEmail)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var systemAdmin = await db.DomainUsers.AsNoTracking()
            .SingleAsync(person => person.Role == UserRole.SystemAdmin && person.Email == systemAdminEmail);
        var through = RichSeedFundTaxPlan.RunsThrough(DateOnly.FromDateTime(DateTime.UtcNow));
        (await db.ValuationRuns.AsNoTracking().Where(run => run.Trigger == ValuationRunTrigger.Manual).OrderBy(run => run.Id)
                .Select(run => new { run.ThroughDate, run.RanByUserId }).ToListAsync())
            .Select(run => (run.ThroughDate, run.RanByUserId))
            .ShouldBe(through.Append(through[^1]).Select(day => (day, (int?)systemAdmin.Id)));
        (await db.InterestRuns.AsNoTracking().Where(run => run.RanByUserId != null).Select(run => run.RanByUserId).ToListAsync())
            .ShouldBe([systemAdmin.Id]);
        (await db.AdvisoryFeeRuns.AsNoTracking().Where(run => run.Trigger == AdvisoryFeeRunTrigger.Manual).Select(run => run.RanByUserId).ToListAsync())
            .ShouldBe([systemAdmin.Id]);
    }
}
