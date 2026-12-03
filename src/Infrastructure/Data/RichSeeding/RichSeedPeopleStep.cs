using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.Users.Commands.CreateAdviser;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Application.Users.Commands.DisableAdviser;
using MyWealthV2.Application.Users.Commands.DisableCustomer;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>The people of the demo tenant the steps act as, by email, with their PublicIds.</summary>
public sealed class RichSeedPeopleDirectory
{
    private readonly Dictionary<string, Guid> _byEmail = new(StringComparer.Ordinal);

    public Guid this[string email] => _byEmail[email];

    public void Add(string email, Guid publicId) => _byEmail[email] = publicId;
}

/// <summary>Rich-demo-seed R9–R13: creates the people of the plan through the commands, as the demo TenantAdmin.</summary>
public static class RichSeedPeopleStep
{
    /// <summary><paramref name="password"/> is the password of every person it creates (rich-seed-outside-development R2).</summary>
    public static async Task<RichSeedPeopleDirectory> RunAsync(
        IServiceProvider services, PeoplePlan plan, string password, CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var people = await SeededPeopleAsync(services, cancellationToken);
        var tenantAdmin = people[DevelopmentIdentitySeeder.TenantAdminEmail];

        // R4: the marker Adviser is the first row written.
        foreach (var adviser in plan.Advisers)
        {
            var id = await actor.SendAsync(tenantAdmin, new CreateAdviserCommand
            {
                Name = adviser.Name,
                Email = adviser.Email,
                Password = password
            }, cancellationToken);
            people.Add(adviser.Email, id);
        }

        foreach (var customer in plan.Customers)
        {
            var id = await actor.SendAsync(tenantAdmin, new CreateCustomerCommand
            {
                Name = customer.Name,
                Email = customer.Email,
                Password = password,
                AdviserId = people[customer.AdviserEmail]
            }, cancellationToken);
            people.Add(customer.Email, id);

            if (customer.TaxProfile is { } profile)
            {
                await actor.SendAsync(tenantAdmin, new SetCustomerTaxProfileCommand
                {
                    Path = id,
                    TaxResidency = profile.Residency.ToString(),
                    IrdNumberHeld = profile.IrdNumberHeld,
                    RwtRatePercent = profile.RwtRatePercent
                }, cancellationToken);
            }
        }

        // R12: the disabled Customers first, so their Adviser has none left to block the disable.
        foreach (var customer in plan.Customers.Where(customer => customer.Disabled))
        {
            await actor.SendAsync(tenantAdmin, new DisableCustomerCommand
            {
                Id = people[customer.Email],
                RowVersion = await RowVersionAsync(services, people[customer.Email], cancellationToken)
            }, cancellationToken);
        }

        foreach (var adviser in plan.Advisers.Where(adviser => adviser.Disabled))
        {
            await actor.SendAsync(tenantAdmin, new DisableAdviserCommand
            {
                Id = people[adviser.Email],
                RowVersion = await RowVersionAsync(services, people[adviser.Email], cancellationToken)
            }, cancellationToken);
        }

        return people;
    }

    /// <summary>The people <c>DevelopmentIdentitySeeder</c> wrote in tenant <c>demo</c>.</summary>
    private static async Task<RichSeedPeopleDirectory> SeededPeopleAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Role != UserRole.Customer || person.Email == TestSeed.DemoCustomerEmail)
            .Where(person => person.TenantId == null
                || db.Tenants.Any(tenant => tenant.Id == person.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(person => new { person.Email, person.PublicId })
            .ToListAsync(cancellationToken);

        var directory = new RichSeedPeopleDirectory();
        foreach (var row in rows)
        {
            directory.Add(row.Email, row.PublicId);
        }

        return directory;
    }

    /// <summary>The row version a read of the person returns, as a disable sends it back.</summary>
    private static async Task<string> RowVersionAsync(IServiceProvider services, Guid publicId, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rowVersion = await db.DomainUsers.AsNoTracking()
            .Where(person => person.PublicId == publicId)
            .Select(person => person.RowVersion)
            .SingleAsync(cancellationToken);
        return Convert.ToBase64String(rowVersion ?? []);
    }
}
