using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;
using RichSeedRunner = MyWealthV2.Infrastructure.Data.RichSeeding.RichSeed;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

// rich-seed-outside-development R4, R5: the platform side runs the demo seed, then ensures the seed base, so the operator
// runs no other seed first.
[Parallelizable]
public class RichSeedBaseRunTests : TestBase
{
    private const string Password = "Showcase-Seed-2026";

    [Test]
    public async Task OnADatabaseWithoutTenantDemo_CreatesItWithTheDemoSeed_ThenTheSeedBase()
    {
        await RichSeedRunner.EnsureBaseAsync(FunctionalTestSetup.WebApiServices, Password, CancellationToken.None);

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = (await db.Tenants.AsNoTracking().SingleOrDefaultAsync(row => row.Code == DemoCatalog.TenantCode)).ShouldNotBeNull();
        demo.ReportingCurrency.Trim().ShouldBe("USD");
        demo.BrokerConnection.ShouldBe(DemoTenantSeed.BrokerConnection);
        (await db.Instruments.CountAsync(row => row.TenantId == demo.Id && row.IsActive))
            .ShouldBe(DemoCatalog.Instruments.Count + SeedBase.SimulatedInstruments.Count);
        (await db.TenantReports.CountAsync(row => row.TenantId == demo.Id)).ShouldBe(DemoCatalog.ReportCodes.Count);
        (await db.ClientMoneyAccounts.CountAsync(row => row.TenantId == demo.Id)).ShouldBe(2);

        foreach (var person in SeedBase.People)
        {
            (await CheckPasswordAsync(person.Email, Password, DemoCatalog.TenantCode)).ShouldBeTrue(person.Email);
        }
    }

    [Test]
    public async Task ASecondTime_WritesNothing()
    {
        await RichSeedRunner.EnsureBaseAsync(FunctionalTestSetup.WebApiServices, Password, CancellationToken.None);
        var before = await CountsAsync();

        await RichSeedRunner.EnsureBaseAsync(FunctionalTestSetup.WebApiServices, "Another-Password-1", CancellationToken.None);

        (await CountsAsync()).ShouldBe(before);
        (await CheckPasswordAsync(DevelopmentIdentitySeeder.TenantAdminEmail, Password, DemoCatalog.TenantCode)).ShouldBeTrue();
    }

    private static async Task<int[]> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return
        [
            await db.Tenants.CountAsync(),
            await db.DomainUsers.CountAsync(),
            await db.Instruments.CountAsync(),
            await db.TenantReports.CountAsync(),
            await db.ClientMoneyAccounts.CountAsync(),
            await db.SafekeepingAccounts.CountAsync(),
            await db.AdvisoryFeeSchedules.CountAsync(),
            await db.TradeFeeSchedules.CountAsync()
        ];
    }
}
