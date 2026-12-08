using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>
/// The world of customer-statement §1.1 (Ned, valued from 15 June to 5 July 2026) and Ava, created before Ned in the order
/// of the Customers, with a Custodial account opened on 20 June and valued through 4 July only, so that her statement of
/// 15 June to 5 July is refused. The statement is turned on for both.
/// </summary>
internal sealed record BatchWorld(CustomerPerformanceWorld World, User Ava, Guid AvaAccount, int AdminId)
{
    public const string Period = """{"from":"2026-06-15","to":"2026-07-05"}""";

    public const string Refusal = "A return can be read only up to the last day the Customer is valued for.";

    public static readonly DateTimeOffset RunAt = new(2026, 12, 8, 1, 15, 0, TimeSpan.Zero);

    public int TenantId => World.Tenant.Id;

    public User Ned => World.Customer;

    public string Token => World.Token;

    public static async Task<BatchWorld> CreateAsync()
    {
        var world = await StatementWorld.CreateAsync();
        var ava = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Ava Early", "ava@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var account = await OpenCustodialAsync(world.Token, ava.PublicId, "NZD", Jun(20));
        await StoreDaysAsync(account, Jun(20), Jul(4), 0m);
        await TurnAsync(world.Token, world.Customer.PublicId, StatementId, enabled: true);
        await TurnAsync(world.Token, ava.PublicId, StatementId, enabled: true);
        await MakeLatestAsync(world.Customer.PublicId);
        return new BatchWorld(world, ava, account, await PersonIdAsync("tess@north.example"));
    }

    /// <summary>Makes the Customer the last one created, so that the Customers of a batch come in a known order.</summary>
    public static async Task MakeLatestAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Users] SET [Created] = DATEADD(SECOND, 1, SYSDATETIMEOFFSET()) WHERE [PublicId] = {customerId}");
    }
}
