using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Accounts;

/// <summary>Due-diligence-file-and-register R7, R8: no account is opened or reopened for a Customer with an end of the
/// business relationship in force, and nothing else reads an end.</summary>
[Parallelizable]
public class RelationshipEndedAccountTests : TestBase
{
    private static Task<HttpResponseMessage> CreateAsync(string token, Guid customerId, string custodyMode, Guid? tenantId = null) =>
        AccountHttp.Send(HttpMethod.Post, "/accounts", token, new Dictionary<string, object?>
        {
            ["customerId"] = customerId,
            ["name"] = "New account",
            ["type"] = custodyMode == "Custodial" ? "Brokerage" : "Bank",
            ["custodyMode"] = custodyMode,
            ["currency"] = "USD",
            ["tenantId"] = tenantId
        }.Where(entry => entry.Value is not null).ToDictionary(entry => entry.Key, entry => entry.Value));

    private static async Task<HttpResponseMessage> ReopenAsync(string token, Guid accountId)
    {
        var item = await EvidenceHttp.ReadAsync(await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}", token));
        return await AccountHttp.Send(HttpMethod.Post, $"/accounts/{accountId}/reopen", token, new
        {
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static async Task ShouldBeEndedAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        var problem = await ProblemResponse.ReadAsync(response);
        problem.Code.ShouldBe("business_relationship_ended", content);
        problem.Title.ShouldBe("The business relationship has ended");
        problem.Detail.ShouldBe("An account can be opened once the end of the business relationship is withdrawn.");
        content.ShouldNotContain(RelationshipHttp.Note);
    }

    private static async Task<int> AccountCountAsync(int customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().CountAsync(account => account.CustomerId == customerId);
    }

    /// <summary>A world whose Customer has an approved record, a client money account in USD and an end in force.</summary>
    private static async Task<NominatedWorld> EndedWorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(world.Customer.PublicId, "USD");
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await RelationshipFixture.EndAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        return world;
    }

    [TestCase("External")]
    [TestCase("Custodial")]
    public async Task ACreate_ForACustomerWithAnEndInForce_IsRefused_ForATenantAdminAndAnAdviser_AndNoAccountIsWritten(string custodyMode)
    {
        var world = await EndedWorldAsync();

        await ShouldBeEndedAsync(await CreateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, custodyMode));
        await ShouldBeEndedAsync(await CreateAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, custodyMode));

        (await AccountCountAsync(world.Customer.Id)).ShouldBe(0);
    }

    [Test]
    public async Task ACreate_ByASystemAdminWithTheTenant_IsRefused()
    {
        var world = await EndedWorldAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        await ShouldBeEndedAsync(await CreateAsync(system.AccessToken, world.Customer.PublicId, "External", world.Tenant.PublicId));
        (await AccountCountAsync(world.Customer.Id)).ShouldBe(0);
    }

    [TestCase("External")]
    [TestCase("Custodial")]
    public async Task AReopen_OfAClosedAccountOfACustomerWithAnEndInForce_IsRefused_AndTheAccountStaysClosed(string custodyMode)
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(
            admin, world.Customer.PublicId, type: custodyMode == "Custodial" ? "Brokerage" : "Bank", currency: "USD",
            custodyMode: custodyMode);
        await RelationshipFixture.EndAsync(admin, world.Customer.PublicId);

        await ShouldBeEndedAsync(await ReopenAsync(admin, account));

        (await EvidenceHttp.ReadAsync(await AccountHttp.Send(HttpMethod.Get, $"/accounts/{account}", admin)))
            .GetProperty("status").GetString().ShouldBe("closed");
    }

    [Test]
    public async Task TheEnd_IsCheckedBeforeTheRestriction()
    {
        var world = await EndedWorldAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await ShouldBeEndedAsync(await CreateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Custodial"));
    }

    [Test]
    public async Task TheEnd_IsCheckedAfterTheClientMoneyAccount()
    {
        var world = await NominatedWorld.CreateAsync();
        await RelationshipFixture.EndAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var response = await CreateAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Custodial");

        (await DecisionHttp.ErrorsAtAsync(response, "Currency")).ShouldNotBeEmpty();
    }

    [Test]
    public async Task AfterAWithdrawal_AnAccountOpensUnderTheGateOfToday()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(world.Customer.PublicId, "USD");
        var end = await RelationshipFixture.EndAsync(admin, world.Customer.PublicId);
        (await RelationshipHttp.WithdrawAsync(admin, world.Customer.PublicId, end)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var custodial = await CreateAsync(admin, world.Customer.PublicId, "Custodial");
        (await ProblemResponse.ReadAsync(custodial)).Code.ShouldBe("due_diligence_not_approved");
        (await CreateAsync(admin, world.Customer.PublicId, "External")).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task AnEnd_DisablesNobody_SetsNoRestriction_AndLeavesTheRecordOpenToWrites()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        await RelationshipFixture.EndAsync(admin, world.Customer.PublicId);

        (await AccountHttp.Send(HttpMethod.Get, "/users/me", world.CustomerToken.AccessToken)).StatusCode
            .ShouldBe(HttpStatusCode.OK);
        var item = await EvidenceHttp.ReadAsync(await AccountHttp.Send(HttpMethod.Get, $"/users/customers/{world.Customer.PublicId}", admin));
        item.GetProperty("restricted").GetBoolean().ShouldBeFalse();
        item.GetProperty("status").GetString().ShouldBe("active");
        (await EvidenceHttp.ReadAsync(await AccountHttp.Send(HttpMethod.Get, RestrictionHttp.Path(world.Customer.PublicId), admin)))
            .GetProperty("items").GetArrayLength().ShouldBe(0);
        await DueDiligenceHttp.SaveAsync(admin, world.Customer.PublicId);
    }
}
