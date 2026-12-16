using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Users.RelationshipEnds;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-file-and-register §9.1: the ends of a business relationship of the rich seed. The first two rich-seed
/// Customers who hold no open account, by email, as far as the scale has them: an end in force for the first, and an end
/// withdrawn for the second, both through the commands by the demo TenantAdmin. The end is on the day of the seed: the
/// seed creates its Customers on that day, and an end takes no day before a Customer was created (R5). Nothing is written
/// when any rich-seed Customer has an end already, so the top-up run adds them once.
/// </summary>
public static partial class RichSeedDueDiligence
{
    /// <summary>The note of the end in force.</summary>
    public const string RelationshipEndNote = "Sample data: an invented end of a relationship.";

    /// <summary>The note of the withdrawal.</summary>
    public const string RelationshipWithdrawalNote = "Sample data: an invented withdrawal.";

    /// <summary>The ends, once; returns how many were stated.</summary>
    public static async Task<int> RelationshipEndsAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        Guid tenantAdmin;
        List<Guid> customers;
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.Tenants.AsNoTracking()
                .Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(tenant => (int?)tenant.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (demo is null)
            {
                return 0;
            }

            var rich = db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
                .Where(person => person.TenantId == demo && person.Role == UserRole.Customer && person.Email.StartsWith("rich-"));
            if (await db.BusinessRelationshipEnds.IgnoreQueryFilters()
                    .AnyAsync(end => rich.Any(person => person.Id == end.CustomerId), cancellationToken))
            {
                return 0;
            }

            customers = await rich
                .Where(person => !db.Accounts.IgnoreQueryFilters()
                    .Any(account => account.CustomerId == person.Id && account.Status == AccountStatus.Open))
                .OrderBy(person => person.Email)
                .Select(person => person.PublicId)
                .Take(2)
                .ToListAsync(cancellationToken);
            tenantAdmin = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking()
                .Where(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail)
                .Select(person => person.PublicId)
                .SingleAsync(cancellationToken);
        }

        var actor = services.GetRequiredService<IRichSeedActor>();
        var today = DateOnly.FromDateTime(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        for (var index = 0; index < customers.Count; index++)
        {
            var end = await actor.SendAsync(tenantAdmin, new StateRelationshipEndCommand
            {
                CustomerId = customers[index],
                EndedOn = today,
                Note = RelationshipEndNote
            }, cancellationToken);
            if (index == 1)
            {
                await actor.SendAsync(tenantAdmin, new WithdrawRelationshipEndCommand
                {
                    CustomerId = customers[index],
                    EndId = end,
                    Note = RelationshipWithdrawalNote
                }, cancellationToken);
            }
        }

        return customers.Count;
    }
}
