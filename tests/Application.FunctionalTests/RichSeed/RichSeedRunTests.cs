using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

// rich-demo-seed R4: once per database. The checks before the first write are RichSeedChecksTests.
[Parallelizable]
public class RichSeedRunTests : TestBase
{
    // The rich seed runs on top of the Development seed, as webapi in Development has written it.
    [SetUp]
    public async Task SeedTheDemoFirm()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        await DevelopmentIdentitySeeder.SeedFirmsAsync(scope.ServiceProvider, CancellationToken.None);
        await TestSeed.SeedAsync(scope.ServiceProvider, CancellationToken.None);
    }

    [Test]
    public async Task MarkerExists_WritesNothing()
    {
        var demo = await DemoTenantAsync();
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 1", RichSeedRunner.MarkerEmail, DevelopmentIdentitySeeder.AdviserPassword, demo.Id);
        var before = await PeopleAsync();

        var result = await RichSeedRunner.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: true, CancellationToken.None);

        result.ShouldBe(RichSeedResult.AlreadySeeded);
        (await PeopleAsync()).ShouldBe(before);
    }

    // rich-seed-fund-tax R25: a database that was seeded before the fund had a tax keeps its fund as it is.
    [Test]
    public async Task MarkerExists_WithAFundWithoutTaxSettings_WritesNothingOfItsTaxAndItsLimits()
    {
        var demo = await DemoTenantAsync();
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 1", RichSeedRunner.MarkerEmail, DevelopmentIdentitySeeder.AdviserPassword, demo.Id);
        await FundUnitDb.InsertAsync(demo.Id);
        var before = await PeopleAsync();

        var result = await RichSeedRunner.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: true, CancellationToken.None);

        result.ShouldBe(RichSeedResult.AlreadySeeded);
        (await PeopleAsync()).ShouldBe(before);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.FundTaxSettings.AnyAsync()).ShouldBeFalse();
        (await db.FundTargetInvestmentMixes.AnyAsync()).ShouldBeFalse();
        (await db.InvestorRateNotices.AnyAsync()).ShouldBeFalse();
        (await db.CustomerTaxProfiles.AnyAsync(row => row.IrdNumber != null)).ShouldBeFalse();
        (await db.FundUpdateSettings.AnyAsync()).ShouldBeFalse();
        (await db.FundLimitBreaches.AnyAsync()).ShouldBeFalse();
        (await db.PricingErrors.AnyAsync()).ShouldBeFalse();
    }

    // rich-seed-outside-development R20: a run that fails after the checks can leave part of its data, and says how to
    // go back.
    [Test]
    public async Task AFailedStep_IsNamed_AndTheLogSaysHowToGoBack()
    {
        var demo = await DemoTenantAsync();
        // The second Adviser of the plan already exists, so the people step fails after the first one is written.
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 2", "rich-adviser-2@localhost", DevelopmentIdentitySeeder.AdviserPassword, demo.Id);
        var logs = new CapturedLogs(FunctionalTestSetup.WebApiServices);

        var result = await RichSeedRunner.RunAsync(
            logs.Services, isDevelopment: true, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m), CancellationToken.None);

        result.ShouldBe(RichSeedResult.Failed);
        logs.Lines.ShouldContain(line => line.StartsWith("Rich seed failed in the step people.")
            && line.Contains("restore the backup taken before the run, or recreate a local database"));
    }

    private static async Task<Tenant> DemoTenantAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);
    }

    private static async Task<string[]> PeopleAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking()
            .OrderBy(row => row.Id)
            .Select(row => row.Email)
            .ToArrayAsync();
    }
}
