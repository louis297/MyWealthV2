using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

// rich-demo-seed R2, R4: Development only, and once per database.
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
    public async Task OutsideDevelopment_WritesNothing()
    {
        var before = await PeopleAsync();

        var result = await RichSeedRunner.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: false, CancellationToken.None);

        result.ShouldBe(RichSeedResult.NotDevelopment);
        (await PeopleAsync()).ShouldBe(before);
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

    [Test]
    public async Task MarkerInAnotherTenant_DoesNotStopTheRun()
    {
        var other = await CreateTenantAsync("Other Firm", "other");
        await CreatePersonAsync(
            UserRole.Adviser, "Rich Adviser 1", RichSeedRunner.MarkerEmail, DevelopmentIdentitySeeder.AdviserPassword, other.Id);

        var result = await RichSeedRunner.RunAsync(
            FunctionalTestSetup.WebApiServices, isDevelopment: true, new RichSeedSettings(RichSeedSettings.DefaultSeed, 0.125m), CancellationToken.None);

        result.ShouldBe(RichSeedResult.Seeded);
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
