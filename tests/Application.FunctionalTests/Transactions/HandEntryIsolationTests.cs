using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R1, §10: on every create route another tenant's Account, an Account the SystemAdmin's
/// tenant does not hold, and an Adviser's unassigned Customer are 404, before any rule that needs the Account.
/// </summary>
[Parallelizable]
public class HandEntryIsolationTests : TestBase
{
    private const string BookedAt = "2026-09-24T09:00:00Z";

    /// <summary>The create routes of R2 that have landed.</summary>
    private static readonly string[] Routes = ["transfer-in", "transfer-out", "interest", "opening", "close-out", "opening-holdings", "buy", "sell", "stock-in", "stock-out", "split", "bonus", "scrip"];

    /// <summary>The routes that name one Instrument.</summary>
    private static readonly string[] InstrumentRoutes = ["buy", "sell", "stock-in", "stock-out", "split", "bonus", "scrip"];

    /// <summary>A valid body of the route, for an Account and an Instrument of <paramref name="world"/>.</summary>
    private static HandEntryBody Body(string route, World world) => route switch
    {
        "transfer-in" => HandEntryHttp.TransferIn(world.AccountId, 10m, BookedAt),
        "transfer-out" => HandEntryHttp.TransferOut(world.AccountId, 10m, BookedAt),
        "interest" => HandEntryHttp.CashEntry(HandEntryHttp.InterestPath, world.AccountId, 10m, BookedAt),
        "opening" => HandEntryHttp.CashEntry(HandEntryHttp.OpeningPath, world.AccountId, 10m, BookedAt),
        "close-out" => HandEntryHttp.CashEntry(HandEntryHttp.CloseOutPath, world.AccountId, 10m, BookedAt),
        "opening-holdings" => HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt, (world.InstrumentId, 1m, 2m)),
        "buy" => HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt),
        "sell" => HandEntryHttp.Trade(HandEntryHttp.SellPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt),
        "stock-in" => HandEntryHttp.StockIn(world.AccountId, world.InstrumentId, 1m, 2m, BookedAt),
        "stock-out" => HandEntryHttp.StockOut(world.AccountId, world.InstrumentId, 1m, BookedAt),
        "split" or "bonus" or "scrip" => HandEntryHttp.ShareChange($"/transactions/{route}", world.AccountId, world.InstrumentId, 2m, BookedAt),
        _ => throw new ArgumentOutOfRangeException(nameof(route), route, null)
    };

    [TestCaseSource(nameof(Routes))]
    public async Task AnotherTenantsAccount_Returns404_EvenWithoutABookedAt(string route)
    {
        var north = await WorldAsync("NZD", "NZD");
        var south = await WorldAsync("NZD", "NZD", tenantCode: "south-advisory");
        var request = Body(route, north);
        request["accountId"] = south.AccountId;

        (await HandEntryHttp.PostAsync(north.Token, request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        request.Remove("bookedAt");
        (await HandEntryHttp.PostAsync(north.Token, request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustodialHttp.TransactionCountAsync(south.AccountId)).ShouldBe(0);
    }

    [TestCaseSource(nameof(InstrumentRoutes))]
    public async Task AnotherTenantsInstrument_Returns404(string route)
    {
        var north = await TradeRouteTests.FundedAsync("NZD", "NZD");
        var south = await WorldAsync("NZD", "NZD", tenantCode: "south-advisory");
        var request = Body(route, north);
        request["instrumentId"] = south.InstrumentId;

        (await HandEntryHttp.PostAsync(north.Token, request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        request["instrumentId"] = Guid.NewGuid();
        (await HandEntryHttp.PostAsync(north.Token, request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustodialHttp.TransactionCountAsync(north.AccountId)).ShouldBe(1);
    }

    [TestCaseSource(nameof(Routes))]
    public async Task TheSystemAdmin_NamingAnotherTenant_GetsA404ForThisTenantsAccount(string route)
    {
        var north = await WorldAsync("NZD", "NZD");
        var south = await WorldAsync("NZD", "NZD", tenantCode: "south-advisory");
        var system = await AccountHttp.SignInSystemAdmin();
        var request = Body(route, north);
        request["tenantId"] = south.TenantPublicId;

        (await HandEntryHttp.PostAsync(system.AccessToken, request)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustodialHttp.TransactionCountAsync(north.AccountId)).ShouldBe(0);
    }

    [TestCaseSource(nameof(Routes))]
    public async Task AnAdvisersUnassignedCustomer_Returns404(string route)
    {
        var world = await WorldAsync("NZD", "NZD");
        await TestApp.CreatePersonAsync(
            UserRole.Adviser, "Bob Adviser", "bob@north-advisory.example", "Password1!", world.TenantId);
        var bob = await FunctionalTestSetup.Oidc.SignInAsync("bob@north-advisory.example", "Password1!", "north-advisory");

        (await HandEntryHttp.PostAsync(bob.AccessToken, Body(route, world))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }
}
