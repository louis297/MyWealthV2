using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Posting §8.1: the list and the item of a Transaction, read back after a <c>POST /transactions/transfer-in</c>. The
/// create tests of each type are in the route fixtures of transaction-create-routes (<see cref="CashEntryRouteTests"/>
/// and the others).
/// </summary>
[Parallelizable]
public class TransactionItemTests : TestBase
{
    [Test]
    public async Task ListWithoutBearer_Returns401WithoutRedirect()
    {
        var get = await TransactionHttp.Send(HttpMethod.Get, "/transactions", accessToken: null);

        get.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        get.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Customer_ReadsOwnTransactions_OtherCustomerIs404()
    {
        var (tenant, adviser, customer, adviserTokens) = await AccountHttp.SignInAdviser();
        var ownAccount = await OpenAccountAsync(adviserTokens.AccessToken, customer.PublicId);
        var ownId = await PostTransferInAsync(adviserTokens.AccessToken, ownAccount);

        var otherCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Pat", "pat@north.example", "Password1!", tenant.Id, adviser.Id);
        var otherAccount = await OpenAccountAsync(adviserTokens.AccessToken, otherCustomer.PublicId);
        var otherId = await PostTransferInAsync(adviserTokens.AccessToken, otherAccount);

        var (_, _, southCustomer, southTokens) = await AccountHttp.SignInAdviser(
            "South Co", "south-co", "ann@south.example", customerEmail: "ned@south.example");
        var southAccount = await OpenAccountAsync(southTokens.AccessToken, southCustomer.PublicId);
        var southId = await PostTransferInAsync(southTokens.AccessToken, southAccount);

        var tokens = await TestApp.IssueAccessTokenAsync(customer);
        var list = await TransactionHttp.Send(HttpMethod.Get, "/transactions", tokens.AccessToken);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        listJson.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ShouldBe([ownId]);

        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{ownId}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions?accountId={ownAccount}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{otherId}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions?accountId={otherAccount}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TransactionHttp.Send(
                HttpMethod.Get, $"/transactions?customerId={otherCustomer.PublicId}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{southId}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions?accountId={southAccount}", tokens.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<Guid> PostTransferInAsync(string accessToken, Guid accountId)
    {
        var response = await HandEntryHttp.PostAsync(accessToken, HandEntryHttp.TransferIn(accountId, 25.00m, "2026-09-24T09:00:00Z"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    [Test]
    public async Task Adviser_PostsTransferInAndGetMatches()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInAdviser();
        var accountId = await OpenAccountAsync(tokens.AccessToken, customer.PublicId);
        const string bookedAt = "2026-09-24T09:00:00+12:00";

        var body = HandEntryHttp.TransferIn(accountId, 100.00m, bookedAt);
        body["memo"] = "  Salary  ";
        body["reference"] = null;
        var response = await HandEntryHttp.PostAsync(tokens.AccessToken, body);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        created.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["id"]);
        var id = created.RootElement.GetProperty("id").GetGuid();

        var get = await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{id}", tokens.AccessToken);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var item = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        item.RootElement.GetProperty("id").GetGuid().ShouldBe(id);
        item.RootElement.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        item.RootElement.TryGetProperty("accountId", out _).ShouldBeFalse();
        item.RootElement.TryGetProperty("customerId", out _).ShouldBeFalse();
        TransactionJson.SingleCash(item.RootElement).GetProperty("accountId").GetGuid().ShouldBe(accountId);
        TransactionJson.SingleCash(item.RootElement).GetProperty("customerId").GetGuid().ShouldBe(customer.PublicId);
        item.RootElement.GetProperty("type").GetString().ShouldBe("TransferIn");
        item.RootElement.TryGetProperty("amount", out _).ShouldBeFalse();
        TransactionJson.SingleCash(item.RootElement).GetProperty("amount").GetDecimal().ShouldBe(100.00m);
        TransactionJson.SingleCash(item.RootElement).GetProperty("currency").GetString().ShouldBe("NZD");
        TransactionJson.SecurityLegs(item.RootElement).ShouldBeEmpty();
        // fixes/utc-instants.md B1: the request offset is not kept; the instant comes back in UTC with Z.
        item.RootElement.GetProperty("bookedAt").GetString().ShouldBe("2026-09-23T21:00:00Z");
        item.RootElement.GetProperty("memo").GetString().ShouldBe("Salary");
        item.RootElement.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
        item.RootElement.GetProperty("originalTransactionId").ValueKind.ShouldBe(JsonValueKind.Null);
        item.RootElement.GetProperty("reversedByTransactionId").ValueKind.ShouldBe(JsonValueKind.Null);
        item.RootElement.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();

        var list = await TransactionHttp.Send(HttpMethod.Get, $"/transactions?accountId={accountId}", tokens.AccessToken);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var page = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        page.RootElement.GetProperty("items").EnumerateArray().Single()
            .GetProperty("bookedAt").GetString().ShouldBe("2026-09-23T21:00:00Z");
    }

    private static async Task<Guid> OpenAccountAsync(string accessToken, Guid customerId)
    {
        return await AccountHttp.OpenAccountAsync(accessToken, customerId);
    }
}
