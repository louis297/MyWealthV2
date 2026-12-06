using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R1–R9, R11, R12, R19, R21: the routes of the family "Cash in and out" and "Opening and
/// close-out" that take one amount.
/// </summary>
[Parallelizable]
public class CashEntryRouteTests : TestBase
{
    private const string BookedAt = "2026-09-24T09:00:00+12:00";

    [Test]
    public async Task NoBearer_Returns401Not302()
    {
        var response = await HandEntryHttp.PostAsync(null, HandEntryHttp.TransferIn(Guid.NewGuid(), 250.00m, BookedAt));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task Customer_Returns403()
    {
        var world = await WorldAsync("NZD", "NZD");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);

        var response = await HandEntryHttp.PostAsync(
            customer.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task TransferIn_PostsATransferIn_WithOnePrincipalLeg_AndALocation()
    {
        var world = await WorldAsync("NZD", "NZD");
        var body = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        body["memo"] = "Rent";
        body["reference"] = "INV-7";

        var response = await HandEntryHttp.PostAsync(world.Token, body);

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        var root = item.RootElement;
        root.GetProperty("type").GetString().ShouldBe("TransferIn");
        root.GetProperty("bookedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.Parse(BookedAt));
        root.GetProperty("memo").GetString().ShouldBe("Rent");
        root.GetProperty("reference").GetString().ShouldBe("INV-7");
        root.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        root.GetProperty("source").GetProperty("id").ValueKind.ShouldBe(JsonValueKind.Null);
        TransactionJson.SecurityLegs(root).ShouldBeEmpty();
        Legs(root).ShouldBe([("Principal", 250.00m, null)]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(250.00m);
    }

    [Test]
    public async Task AnAssignedAdviser_PostsOnTheirCustomersAccount()
    {
        var world = await WorldAsync("NZD", "NZD");
        var adviser = await TestApp.IssueAccessTokenAsync(world.Adviser);

        var response = await HandEntryHttp.PostAsync(
            adviser.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt));

        await CustodialHttp.ReadIdAsync(response);
    }

    [Test]
    public async Task TenantAdminOmitsTenantId_SystemAdminMustSendIt()
    {
        var world = await WorldAsync("NZD", "NZD");
        var withTenant = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        withTenant["tenantId"] = world.TenantPublicId;

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, withTenant))).ShouldContainKey("TenantId");
        var system = await AccountHttp.SignInSystemAdmin();
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            system.AccessToken, HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt)))).ShouldContainKey("TenantId");
        var unknown = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        unknown["tenantId"] = Guid.NewGuid();
        (await HandEntryHttp.PostAsync(system.AccessToken, unknown)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(system.AccessToken, withTenant));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task IdempotencyKey_IsRequired_ReplaysTheId_AndRefusesAnotherBodyOrAnotherRoute()
    {
        var world = await WorldAsync("NZD", "NZD");
        var body = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);

        var missing = await TransactionHttp.Send(HttpMethod.Post, HandEntryHttp.TransferInPath, world.Token, body);
        (await CustodialHttp.ErrorsAsync(missing)).ShouldContainKey("IdempotencyKey");

        var key = Guid.NewGuid();
        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, body, key))).ShouldBe(first);

        var changed = HandEntryHttp.TransferIn(world.AccountId, 250.00m, BookedAt);
        changed["memo"] = "Another";
        (await HandEntryHttp.PostAsync(world.Token, changed, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        // R8: the path is in the hash, so the key on another route is another request.
        (await ExternalDividendTests.PostAsync(world.Token, ExampleA(world), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }
}
