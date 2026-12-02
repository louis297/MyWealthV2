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

// rich-demo-seed R9–R13: the people of the plan, created through the commands by the demo TenantAdmin.
[Parallelizable]
public class RichSeedPeopleTests : TestBase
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
    public async Task Run_CreatesThePlannedAdvisersAndCustomersInTenantDemo()
    {
        var plan = RichSeedPeople.Plan(Small);

        var result = await RunAsync();

        result.ShouldBe(RichSeedResult.Seeded);
        var people = await PeopleOfDemoAsync();
        foreach (var adviser in plan.Advisers)
        {
            var row = people.Where(person => person.Email == adviser.Email).ShouldHaveSingleItem();
            row.Role.ShouldBe(UserRole.Adviser);
            row.Name.ShouldBe(adviser.Name);
            row.Status.ShouldBe(adviser.Disabled ? UserStatus.Disabled : UserStatus.Active);
        }

        foreach (var customer in plan.Customers)
        {
            var row = people.Where(person => person.Email == customer.Email).ShouldHaveSingleItem();
            row.Role.ShouldBe(UserRole.Customer);
            row.Name.ShouldBe(customer.Name);
            row.Status.ShouldBe(customer.Disabled ? UserStatus.Disabled : UserStatus.Active);
            people.Single(person => person.Id == row.AdviserId).Email.ShouldBe(customer.AdviserEmail);
        }
    }

    [Test]
    public async Task Run_CustomersCanSignInWithTheDevelopmentPassword()
    {
        var plan = RichSeedPeople.Plan(Small);

        await RunAsync();

        var active = plan.Customers.First(customer => !customer.Disabled);
        (await CheckPasswordAsync(active.Email, DevelopmentIdentitySeeder.AdviserPassword, DevelopmentIdentitySeeder.DemoTenantCode))
            .ShouldBeTrue();
    }

    [Test]
    public async Task Run_SavesThePlannedTaxProfiles()
    {
        var plan = RichSeedPeople.Plan(Small);

        await RunAsync();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var customer in plan.Customers)
        {
            var profile = await db.CustomerTaxProfiles.AsNoTracking()
                .Where(row => db.DomainUsers.Any(person => person.Id == row.UserId && person.Email == customer.Email))
                .SingleOrDefaultAsync();
            if (customer.TaxProfile is null)
            {
                profile.ShouldBeNull();
                continue;
            }

            profile.ShouldNotBeNull();
            profile.TaxResidency.ShouldBe(customer.TaxProfile.Residency);
            profile.IrdNumberHeld.ShouldBe(customer.TaxProfile.IrdNumberHeld);
            profile.RwtRatePercent.ShouldBe(customer.TaxProfile.RwtRatePercent);
        }
    }

    [Test]
    public async Task Run_IsWrittenByTheDemoTenantAdmin()
    {
        await RunAsync();

        var tenantAdmin = (await PeopleOfDemoAsync()).Single(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        var created = (await PeopleOfDemoAsync()).Where(person => person.Email.StartsWith("rich-")).ToList();
        created.ShouldNotBeEmpty();
        created.ShouldAllBe(person => person.CreatedBy == tenantAdmin.IdentityUserId);
    }

    [Test]
    public async Task SecondRun_CreatesNoOneElse()
    {
        await RunAsync();
        var before = (await PeopleOfDemoAsync()).Count;

        (await RunAsync()).ShouldBe(RichSeedResult.AlreadySeeded);

        (await PeopleOfDemoAsync()).Count.ShouldBe(before);
    }

    [Test]
    public async Task Run_LeavesDemo2Alone()
    {
        var before = await PeopleOfAsync(DevelopmentIdentitySeeder.SecondTenantCode);

        await RunAsync();

        (await PeopleOfAsync(DevelopmentIdentitySeeder.SecondTenantCode)).Select(person => person.Email)
            .ShouldBe(before.Select(person => person.Email));
    }

    private static Task<RichSeedResult> RunAsync() =>
        RichSeedRunner.RunAsync(FunctionalTestSetup.WebApiServices, isDevelopment: true, Small, CancellationToken.None);

    private static Task<List<User>> PeopleOfDemoAsync() => PeopleOfAsync(DevelopmentIdentitySeeder.DemoTenantCode);

    private static async Task<List<User>> PeopleOfAsync(string tenantCode)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.AsNoTracking()
            .Where(person => db.Tenants.Any(tenant => tenant.Id == person.TenantId && tenant.Code == tenantCode))
            .OrderBy(person => person.Id)
            .ToListAsync();
    }
}
