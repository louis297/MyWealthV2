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
internal static class RichSeedPeopleChecks
{
    private static RichSeedSettings Small => RichSeedWholeRunTests.Settings;

    internal static async Task Run_CreatesThePlannedAdvisersAndCustomersInTenantDemo()
    {
        var plan = RichSeedPeople.Plan(Small);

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

    internal static async Task Run_CustomersCanSignInWithTheDevelopmentPassword()
    {
        var plan = RichSeedPeople.Plan(Small);

        var active = plan.Customers.First(customer => !customer.Disabled);
        (await CheckPasswordAsync(active.Email, DevelopmentIdentitySeeder.AdviserPassword, DevelopmentIdentitySeeder.DemoTenantCode))
            .ShouldBeTrue();
    }

    internal static async Task Run_SavesThePlannedTaxProfiles()
    {
        var plan = RichSeedPeople.Plan(Small);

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

    internal static async Task Run_IsWrittenByTheDemoTenantAdmin()
    {
        var tenantAdmin = (await PeopleOfDemoAsync()).Single(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);
        var created = (await PeopleOfDemoAsync()).Where(person => person.Email.StartsWith("rich-")).ToList();
        created.ShouldNotBeEmpty();
        created.ShouldAllBe(person => person.CreatedBy == tenantAdmin.IdentityUserId);
    }

    /// <summary>The emails of the people of a tenant, in the order they were created.</summary>
    internal static async Task<List<string>> EmailsOfAsync(string tenantCode) =>
        (await PeopleOfAsync(tenantCode)).Select(person => person.Email).ToList();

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
