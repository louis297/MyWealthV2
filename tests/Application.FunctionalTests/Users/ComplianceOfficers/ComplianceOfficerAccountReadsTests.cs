using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Application.FunctionalTests.Withdrawals;

namespace MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

/// <summary>Compliance-role R9, R12: an officer reads the accounts of the Tenant and what moves on them, and writes none
/// of it.</summary>
[Parallelizable]
public class ComplianceOfficerAccountReadsTests : TestBase
{
    [Test]
    public async Task AnOfficer_ReadsAnAccount_ItsTransactions_AWithdrawal_ABankAccount_AndTheTransfers()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var withdrawal = await world.RequestAsync(100m);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var account = world.AccountId;

        (await Ids("/accounts?pageSize=100", officer)).ShouldContain(account);
        (await Send(HttpMethod.Get, $"/accounts/{account}", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, $"/accounts/{account}/cash-balance", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, $"/accounts/{account}/holdings", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Ids($"/transactions?accountId={account}", officer)).ShouldNotBeEmpty();
        (await Ids("/withdrawals", officer)).ShouldContain(withdrawal);
        (await Send(HttpMethod.Get, $"/withdrawals/{withdrawal}", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Ids("/nominated-bank-accounts", officer)).ShouldContain(world.NominatedBankAccountId);
        (await Send(HttpMethod.Get, $"/nominated-bank-accounts/{world.NominatedBankAccountId}", officer))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, "/in-kind-transfers", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task AnOfficer_WritesNoAccountAndNoMoney()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var withdrawal = await world.RequestAsync(100m);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        const string rowVersion = "AAAAAAAAAAA=";

        (await Send(HttpMethod.Post, "/accounts", officer, new
        {
            customerId = world.Customer.PublicId, name = "More", type = "Bank", custodyMode = "External", currency = "NZD"
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/withdrawals/{withdrawal}/approve", officer, new { rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, "/withdrawals", officer, WithdrawalHttp.Body(world.AccountId, world.NominatedBankAccountId, 1m)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, "/nominated-bank-accounts", officer, NominatedBankAccountHttp.Body(world.Customer.PublicId)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/nominated-bank-accounts/{world.NominatedBankAccountId}/verify", officer, new { note = "Seen", rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, "/in-kind-transfers", officer, new { }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, "/orders", officer, new { }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/users/advisers", officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/portfolios", officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/fees/trade-schedules", officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnAccountAWithdrawalAndABankAccountOfAnotherTenant_Return404()
    {
        var world = await WithdrawalWorld.CreateAsync();
        var other = await WithdrawalWorld.CreateAsync("South Co", "south-co");
        var withdrawal = await other.RequestAsync(100m);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        (await Send(HttpMethod.Get, $"/accounts/{other.AccountId}", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"/withdrawals/{withdrawal}", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"/nominated-bank-accounts/{other.NominatedBankAccountId}", officer))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Ids("/accounts?pageSize=100", officer)).ShouldNotContain(other.AccountId);
    }

    private static Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, object? body = null) =>
        TenantAdminHttp.Send(method, path, token, body);

    private static async Task<Guid[]> Ids(string path, string token)
    {
        var response = await Send(HttpMethod.Get, path, token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
    }
}
