using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Domain.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R16, R17: <c>POST /transactions/stock-in</c> takes the Instrument, the quantity and the
/// cost at the top level; <c>/stock-out</c> takes no cost, which comes from the holding at the entry's place.
/// </summary>
[Parallelizable]
public class StockMovementRouteTests : TestBase
{
    private const string BookedAt = "2026-10-02T00:00:00Z";

    [TestCase(HandEntryHttp.StockInPath)]
    [TestCase(HandEntryHttp.StockOutPath)]
    public async Task NoBearer_Returns401Not302_AndACustomer_Returns403(string route)
    {
        var world = await WorldAsync("NZD", "NZD");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);
        var body = StockIn(world, 1m, 2m);
        var request = route == HandEntryHttp.StockInPath ? body : StockOut(world, 1m);

        var anonymous = await HandEntryHttp.PostAsync(null, request);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await HandEntryHttp.PostAsync(customer.AccessToken, request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task StockIn_BooksTheQuantityAtTheCallersCost_WithNoCash_AndALocation()
    {
        var world = await WorldAsync("NZD", "NZD");

        var response = await HandEntryHttp.PostAsync(world.Token, StockIn(world, 100m, 2500.00m));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("StockIn");
        item.RootElement.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        TransactionJson.CashLegs(item.RootElement).ShouldBeEmpty();
        var leg = TransactionJson.SecurityLegs(item.RootElement).ShouldHaveSingleItem();
        (leg.GetProperty("quantity").GetDecimal(), leg.GetProperty("cost").GetDecimal()).ShouldBe((100m, 2500.00m));
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((100m, 2500.00m));
    }

    [Test]
    public async Task StockOut_ReleasesTheAverageCostOfTheHoldingAtTheEntrysPlace()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 100m, 2500.00m)));

        var response = await HandEntryHttp.PostAsync(world.Token, StockOut(world, 40m, "2026-10-03T00:00:00Z"));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("StockOut");
        var leg = TransactionJson.SecurityLegs(item.RootElement).ShouldHaveSingleItem();
        (leg.GetProperty("quantity").GetDecimal(), leg.GetProperty("cost").GetDecimal()).ShouldBe((-40m, -1000.00m));
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((60m, 1500.00m));
    }

    [Test]
    public async Task StockOut_OfMoreThanIsHeld_IsRefused()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 10m, 100m)));

        var response = await HandEntryHttp.PostAsync(world.Token, StockOut(world, 11m, "2026-10-03T00:00:00Z"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task Cost_IsRequiredAndNotNegative_AtCost_AndQuantity_AtQuantity()
    {
        var world = await WorldAsync("NZD", "NZD");
        var withoutCost = StockIn(world, 1m, 1m);
        withoutCost.Remove("cost");

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, withoutCost))).ShouldContainKey("Cost");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 1m, -1m)))).ShouldContainKey("Cost");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 0m, 1m)))).ShouldContainKey("Quantity");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, StockOut(world, -1m)))).ShouldContainKey("Quantity");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 1m, 0m)));
    }

    [Test]
    public async Task ADisabledInstrument_Returns400AtInstrumentId()
    {
        var world = await WorldAsync("NZD", "NZD");
        await TradeRouteTests.DisableInstrumentAsync(world.InstrumentId);

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 1m, 1m))))["InstrumentId"]
            .ShouldBe(["Instrument is disabled."]);
    }

    [Test]
    public async Task ACostOnStockOut_OrAFieldOfAnotherFamily_Returns400BadRequest()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 10m, 100m)));
        var withCost = StockOut(world, 1m);
        withCost["cost"] = 10m;
        var withPrice = StockIn(world, 1m, 1m);
        withPrice["price"] = 1m;
        var withType = StockIn(world, 1m, 1m);
        withType["type"] = "StockIn";
        var withSecurity = StockOut(world, 1m);
        withSecurity["security"] = Array.Empty<object>();
        var withFee = StockIn(world, 1m, 1m);
        withFee["fee"] = 1m;

        foreach (var body in new[] { withCost, withPrice, withType, withSecurity, withFee })
        {
            await CashEntryRouteTests.AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, body));
        }

        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix()
    {
        var world = await WorldAsync("NZD", "NZD");
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var key = Guid.NewGuid();

        foreach (var body in new[]
                 {
                     HandEntryHttp.StockIn(custodial, world.InstrumentId, 1m, 1m, null),
                     HandEntryHttp.StockOut(custodial, world.InstrumentId, 1m, null)
                 })
        {
            (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, body, key)))["AccountId"]
                .ShouldBe([CustodyRules.StockMessage]);
        }

        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [Test]
    public async Task IdempotencyKey_ReplaysTheId_AndRefusesTheOtherRoute()
    {
        var world = await WorldAsync("NZD", "NZD");
        var key = Guid.NewGuid();

        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 10m, 100m), key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, StockIn(world, 10m, 100m), key))).ShouldBe(first);
        (await HandEntryHttp.PostAsync(world.Token, StockOut(world, 10m), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    private static HandEntryBody StockIn(World world, decimal quantity, decimal cost) =>
        HandEntryHttp.StockIn(world.AccountId, world.InstrumentId, quantity, cost, BookedAt);

    private static HandEntryBody StockOut(World world, decimal quantity, string bookedAt = BookedAt) =>
        HandEntryHttp.StockOut(world.AccountId, world.InstrumentId, quantity, bookedAt);
}
