using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.DueDiligenceHttp;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-records R27, R28: nothing of a record in a log, an event or another item.</summary>
[Parallelizable]
public class DueDiligencePrivacyTests : TestBase
{
    private static readonly string[] Values =
        [FamilyName, DateOfBirth, AddressLine, Purpose, SourceOfFunds, ExpectedActivity, "Mere"];

    [Test]
    public async Task AWriteThatSucceeds_LogsTheCommandTheCallerAndTheCustomer_AndNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        Logs().Clear();

        await SaveAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await GetAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await GetMineAsync(world.CustomerToken.AccessToken);

        var lines = Logs().Lines;
        lines.ShouldContain(line => line.Contains("SaveCustomerDueDiligenceCommand")
                                    && line.Contains(world.Customer.PublicId.ToString()));
        ShouldHoldNoValue(lines);
    }

    [Test]
    public async Task WritesThatFail_LogNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);
        Logs().Clear();
        var invalid = Body(RowVersionOf(await GetAsync(token, world.Customer.PublicId)));
        DepositsOf(invalid)["currency"] = "XYZ";
        PersonOf(invalid)["dateOfBirth"] = "2999-01-01";
        var stale = Body(StaleRowVersion);
        var unknownField = Body();
        PersonOf(unknownField)["occupation"] = Purpose;

        (await PutAsync(token, world.Customer.PublicId, invalid)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PutAsync(token, world.Customer.PublicId, stale)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await PutAsync(token, world.Customer.PublicId, unknownField)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        ShouldHoldNoValue(lines);
        lines.ShouldAllBe(line => !line.Contains("2999") && !line.Contains("XYZ"));
    }

    [Test]
    public async Task AWrite_RaisesNoOutboxMessage()
    {
        var world = await NominatedWorld.CreateAsync();
        var before = await OutboxCountAsync();

        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await SaveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await OutboxCountAsync()).ShouldBe(before);
    }

    [Test]
    public async Task TheCustomerListAndTheCustomerItem_HoldNoValue()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await SaveAsync(token, world.Customer.PublicId);

        foreach (var path in new[] { "/users/customers", $"/users/customers/{world.Customer.PublicId}", "/users/me" })
        {
            var response = await Send(HttpMethod.Get, path, path == "/users/me" ? world.CustomerToken.AccessToken : token);
            var content = await response.Content.ReadAsStringAsync();
            response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
            foreach (var value in Values)
            {
                content.ShouldNotContain(value, customMessage: path);
            }
        }
    }

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    private static void ShouldHoldNoValue(IReadOnlyList<string> lines)
    {
        foreach (var value in Values)
        {
            lines.ShouldAllBe(line => !line.Contains(value), value);
        }
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.IgnoreQueryFilters().CountAsync();
    }
}
