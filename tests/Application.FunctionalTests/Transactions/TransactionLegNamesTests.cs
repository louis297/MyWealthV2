using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.Users.Customers;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// names-not-ids S1: each leg of the Transaction item carries the names beside its ids, as stored at the read.
/// </summary>
[Parallelizable]
public class TransactionLegNamesTests : TestBase
{
    private const string BookedAt = "2026-10-11T10:00:00Z";

    [Test]
    public async Task ABuy_NamesItsLegs_OnGetAndList_ForTheTenantAdminTheAdviserAndTheCustomer()
    {
        var world = await BuyWorldAsync();
        var adviser = await FunctionalTestSetup.Oidc.SignInAsync("ann@north.example", "Password1!", "north-advisory");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);

        foreach (var token in new[] { world.TenantAdmin.AccessToken, adviser.AccessToken, customer.AccessToken })
        {
            using var item = await GetAsync(token, world.BuyId);
            AssertBuyNames(item.RootElement, "Ned brokerage", "Ned North", "BBB", "BBB Holdings");

            using var list = await ListAsync(token, $"/transactions?accountId={world.AccountId}&type=Buy");
            var listed = list.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
            AssertBuyNames(listed, "Ned brokerage", "Ned North", "BBB", "BBB Holdings");
        }
    }

    [Test]
    public async Task NamesChangedAfterThePosting_AreReadAsTheyAreNow()
    {
        var world = await BuyWorldAsync();
        var token = world.TenantAdmin.AccessToken;

        (await AccountHttp.Send(HttpMethod.Put, $"/accounts/{world.AccountId}", token, new
        {
            name = "Ned trading",
            rowVersion = await RowVersionAsync(token, $"/accounts/{world.AccountId}")
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CustomerHttp.Send(HttpMethod.Put, $"/users/customers/{world.Customer.PublicId}", token, new
        {
            name = "Ned North Ltd",
            rowVersion = await RowVersionAsync(token, $"/users/customers/{world.Customer.PublicId}")
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{world.InstrumentId}", token, new
        {
            symbol = "BBC",
            name = "BBC Holdings",
            rowVersion = await RowVersionAsync(token, $"/instruments/{world.InstrumentId}")
        })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var item = await GetAsync(token, world.BuyId);
        AssertBuyNames(item.RootElement, "Ned trading", "Ned North Ltd", "BBC", "BBC Holdings");
    }

    [Test]
    public async Task AnInternalTransfer_ReadByOneAdviser_NamesOnlyTheirSide()
    {
        var world = await LegAccountsFixture.CreateAsync();
        await InternalTransferTests.FundAsync(world, world.NedAccountId, 100m);
        var transferId = await LegAccountsFixture.ReadIdAsync(await InternalTransferTests.PostAsync(
            world.TenantAdmin.AccessToken,
            InternalTransferTests.Body(world.NedAccountId, world.NoraAccountId, 30m)));

        var get = await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{transferId}", world.Bob.AccessToken);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        var raw = await get.Content.ReadAsStringAsync();
        using var item = JsonDocument.Parse(raw);

        var leg = TransactionJson.SingleCash(item.RootElement);
        leg.GetProperty("accountName").GetString().ShouldBe("Nora bank");
        leg.GetProperty("customerName").GetString().ShouldBe("Nora North");
        raw.ShouldNotContain("Ned bank");
        raw.ShouldNotContain("Ned North");
    }

    [Test]
    public async Task ATransactionOfAnotherTenant_Is404()
    {
        var world = await BuyWorldAsync();
        var (_, _, _, south) = await AccountHttp.SignInAdviser(
            tenantName: "South Advisory",
            tenantCode: "south-advisory",
            email: "sam@south.example",
            customerEmail: "sue@south.example");

        (await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{world.BuyId}", south.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static void AssertBuyNames(
        JsonElement item,
        string accountName,
        string customerName,
        string symbol,
        string instrumentName)
    {
        var cash = TransactionJson.CashLegs(item).ShouldHaveSingleItem();
        cash.GetProperty("accountName").GetString().ShouldBe(accountName);
        cash.GetProperty("customerName").GetString().ShouldBe(customerName);

        var security = TransactionJson.SecurityLegs(item).ShouldHaveSingleItem();
        security.GetProperty("accountName").GetString().ShouldBe(accountName);
        security.GetProperty("customerName").GetString().ShouldBe(customerName);
        security.GetProperty("symbol").GetString().ShouldBe(symbol);
        security.GetProperty("instrumentName").GetString().ShouldBe(instrumentName);
    }

    private sealed record BuyWorld(
        User Customer,
        TokenResponse TenantAdmin,
        Guid AccountId,
        Guid InstrumentId,
        Guid BuyId);

    /// <summary>A TenantAdmin's firm with Ned North, his External Brokerage account "Ned brokerage" and a Buy of BBB.</summary>
    private static async Task<BuyWorld> BuyWorldAsync()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(
            token, customer.PublicId, name: "Ned brokerage", type: "Brokerage", currency: "USD");

        var instrument = await InstrumentHttp.Send(HttpMethod.Post, "/instruments", token, new
        {
            symbol = "BBB",
            name = "BBB Holdings",
            quoteCurrency = "USD"
        });
        var instrumentId = await LegAccountsFixture.ReadIdAsync(instrument);
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await TestPrices.UpsertAsync(db, instrumentId, 10m, "USD");
        }

        (await TransactionHttp.Send(HttpMethod.Post, "/transactions", token, new
        {
            accountId,
            type = "TransferIn",
            amount = 100m,
            bookedAt = BookedAt
        }, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.Created);

        var buyId = await LegAccountsFixture.ReadIdAsync(await TransactionHttp.Send(HttpMethod.Post, "/transactions", token, new
        {
            accountId,
            type = "Buy",
            bookedAt = BookedAt,
            security = new[] { new { instrumentId, quantity = 2m, price = 10m } }
        }, Guid.NewGuid()));

        return new BuyWorld(customer, tokens, accountId, instrumentId, buyId);
    }

    private static async Task<JsonDocument> GetAsync(string accessToken, Guid id)
    {
        var response = await TransactionHttp.Send(HttpMethod.Get, $"/transactions/{id}", accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonDocument> ListAsync(string accessToken, string path)
    {
        var response = await TransactionHttp.Send(HttpMethod.Get, path, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static async Task<string> RowVersionAsync(string accessToken, string path)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, path, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("rowVersion").GetString()!;
    }
}
