using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static TestApp;

// rich-seed-outside-development R10: the valuation, interest and advisory fee runs are started as the Active SystemAdmin
// who was created first.
[Parallelizable]
public class RichSeedSystemAdminTests : TestBase
{
    [Test]
    public async Task TheActiveSystemAdminCreatedFirst_StartsTheRuns()
    {
        var disabledEarliest = await CreatePersonAsync(UserRole.SystemAdmin, "Old Admin", "old-admin@example.com", "Old-Admin-2026");
        var bootstrap = await CreatePersonAsync(UserRole.SystemAdmin, "Owner", "owner@example.com", "Owner-Admin-2026");
        await CreatePersonAsync(UserRole.SystemAdmin, "Later Admin", "later-admin@example.com", "Later-Admin-2026");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.DomainUsers.Where(row => row.Id == disabledEarliest.Id).ExecuteUpdateAsync(row => row
                .SetProperty(person => person.Created, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
                .SetProperty(person => person.Status, UserStatus.Disabled));
            await db.DomainUsers.Where(row => row.Id == bootstrap.Id).ExecuteUpdateAsync(row => row
                .SetProperty(person => person.Created, new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)));
        }

        var systemAdmin = await RichSeedClose.SystemAdminAsync(FunctionalTestSetup.WebApiServices, CancellationToken.None);

        systemAdmin.ShouldBe(bootstrap.PublicId);
    }
}
