using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.ClientMoneyAccounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Accounts;

/// <summary>Due-diligence-decision R26 to R29: a Custodial account is opened, and reopened, only for a Customer whose
/// due diligence record is approved; nothing else stops, and the Customers from before keep everything.</summary>
[Parallelizable]
public class CustodialGateTests : TestBase
{
    private const string Detail = "A Custodial account can be opened once the customer's due diligence record is approved.";

    private static async Task<HttpResponseMessage> OpenAsync(
        string accessToken, Guid customerId, string custodyMode = "Custodial", Guid? tenantId = null)
    {
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(customerId, "NZD");
        object body = tenantId is { } tenant
            ? new { tenantId = tenant, customerId, name = "Managed", type = "Brokerage", custodyMode, currency = "NZD" }
            : new { customerId, name = "Managed", type = "Brokerage", custodyMode, currency = "NZD" };
        return await AccountHttp.Send(HttpMethod.Post, "/accounts", accessToken, body);
    }

    private static async Task ShouldBeNotApprovedAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        var problem = await ProblemResponse.ReadAsync(response);
        problem.Code.ShouldBe("due_diligence_not_approved");
        problem.Title.ShouldBe("Due diligence is not approved");
        problem.Detail.ShouldBe(Detail);
    }

    private static async Task<int> AccountCountAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters()
            .CountAsync(account => db.DomainUsers.Any(user => user.Id == account.CustomerId && user.PublicId == customerId));
    }

    [Test]
    public async Task ACustomerWithNoRecord_GetsNoCustodialAccount_ButAnExternalOne()
    {
        var world = await NominatedWorld.CreateAsync();

        await ShouldBeNotApprovedAsync(await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId));
        (await AccountCountAsync(world.Customer.PublicId)).ShouldBe(0);

        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "External")).StatusCode
            .ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task ARecordInPreparation_Submitted_OrDeclined_OpensNoCustodialAccount()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        await ShouldBeNotApprovedAsync(await OpenAsync(token, world.Customer.PublicId));
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await ShouldBeNotApprovedAsync(await OpenAsync(token, world.Customer.PublicId));
        await DecisionHttp.DeclineAsync(token, world.Customer.PublicId);
        await ShouldBeNotApprovedAsync(await OpenAsync(token, world.Customer.PublicId));

        (await AccountCountAsync(world.Customer.PublicId)).ShouldBe(0);
    }

    [Test]
    public async Task AnApprovedRecord_OpensACustodialAccount_AlsoWithADeclinedChange()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();

        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Created);

        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.DeclineAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task AVerificationWithdrawnAfterTheApproval_StopsNoOpening()
    {
        var (world, _, verification) = await DecisionHttp.ApprovedWorldAsync();
        (await EvidenceHttp.WithdrawAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, verification))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OpenAsync(world.AdviserToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task ASystemAdminWithATenantId_MeetsTheGate()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        await ShouldBeNotApprovedAsync(
            await OpenAsync(system.AccessToken, world.Customer.PublicId, tenantId: world.Tenant.PublicId));
    }

    [Test]
    public async Task AClosedCustodialAccount_IsReopenedOnlyOnceTheRecordIsApproved()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var account = await FromBeforeAsync(token, world.Customer.PublicId);
        (await CustodialHttp.CloseAsync(token, account)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ShouldBeNotApprovedAsync(await ReopenAsync(token, account));
        (await AccountStatusAsync(account)).ShouldBe(AccountStatus.Closed);

        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        (await ReopenAsync(token, account)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await AccountStatusAsync(account)).ShouldBe(AccountStatus.Open);
    }

    [Test]
    public async Task AnOpenCustodialAccount_AndAClosedExternalOne_ReopenAsToday_WithoutARecord()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var custodial = await FromBeforeAsync(token, world.Customer.PublicId);
        var external = await AccountHttp.OpenAccountAsync(token, world.Customer.PublicId);
        (await CustodialHttp.CloseAsync(token, external)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await ReopenAsync(token, custodial)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ReopenAsync(token, external)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task ACustodialAccountFromBefore_WithoutARecord_StillHasItsReceiptMatched()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await FromBeforeAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "USD");
        await ClientMoneyHttp.EnsureActiveForCustomerAsync(world.Customer.PublicId, "USD");
        var clientMoney = await BankFeedHttp.ClientMoneyAccountAsync(world.Tenant.Id, "USD");
        var reference = await BankFeedHttp.DepositReferenceAsync(account);

        var sent = BankFeedHttp.Feed.AddReceipt(clientMoney.AccountNumber, 250m, "USD", reference);
        await BankFeedHttp.RunAsync();

        (await BankFeedHttp.LineAsync(sent.Id!)).Status.ShouldBe(BankStatementLineStatus.Matched);
        (await DecisionHttp.StoredRecordAsync(world.Customer.PublicId)).ShouldBeNull();
    }

    /// <summary>R29: a Custodial account of a Customer from before this slice, with its deposit reference and no
    /// record: opened External, then made Custodial in the database.</summary>
    private static async Task<Guid> FromBeforeAsync(string token, Guid customerId, string currency = "NZD")
    {
        var account = await AccountHttp.OpenAccountAsync(token, customerId, "From before", "Brokerage", currency);
        await ValuationRunDb.MakeCustodialAsync(account, DateTimeOffset.UtcNow.AddDays(-30));
        return account;
    }

    private static async Task<HttpResponseMessage> ReopenAsync(string token, Guid accountId)
    {
        var item = await AccountHttp.Send(HttpMethod.Get, $"/accounts/{accountId}", token);
        using var json = JsonDocument.Parse(await item.Content.ReadAsStringAsync());
        var rowVersion = json.RootElement.GetProperty("rowVersion").GetString();
        return await AccountHttp.Send(HttpMethod.Post, $"/accounts/{accountId}/reopen", token, new { rowVersion });
    }

    private static async Task<AccountStatus> AccountStatusAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId).Select(row => row.Status).SingleAsync();
    }
}
