using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Domain.Custody;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R19–R21: <c>POST /transactions/opening</c>, <c>/close-out</c> and
/// <c>/opening-holdings</c>, the first and the last entries of an External account.
/// </summary>
[Parallelizable]
public class OpeningRouteTests : TestBase
{
    private const string BookedAt = "2026-01-01T00:00:00Z";
    private const string OpeningMessage = "Opening balances on a Custodial account come from a migration batch.";

    [TestCase(HandEntryHttp.OpeningPath)]
    [TestCase(HandEntryHttp.CloseOutPath)]
    [TestCase(HandEntryHttp.OpeningHoldingsPath)]
    public async Task NoBearer_Returns401Not302_AndACustomer_Returns403(string route)
    {
        var world = await WorldAsync("NZD", "NZD");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);
        var body = route == HandEntryHttp.OpeningHoldingsPath
            ? HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt, (world.InstrumentId, 1m, 1m))
            : HandEntryHttp.CashEntry(route, world.AccountId, 10m, BookedAt);

        var anonymous = await HandEntryHttp.PostAsync(null, body);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await HandEntryHttp.PostAsync(customer.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Opening_IsTheFirstEntry_OnlyOnce_WithALocation()
    {
        var world = await WorldAsync("NZD", "NZD");

        var response = await HandEntryHttp.PostAsync(world.Token, Opening(world, 25.00m));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("Opening");
        Legs(item.RootElement).ShouldBe([("Principal", 25.00m, null)]);
        var again = await HandEntryHttp.PostAsync(world.Token, Opening(world, 5m, "2026-01-02T00:00:00Z"));
        (await CustodialHttp.ErrorsAsync(again))[string.Empty]
            .ShouldBe(["Opening is allowed only while the account has no other transaction."]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(25.00m);
    }

    [TestCase(HandEntryHttp.OpeningPath)]
    [TestCase(HandEntryHttp.CloseOutPath)]
    public async Task AnAmountNotAbove0_Returns400AtAmount(string route)
    {
        var world = await WorldAsync("NZD", "NZD");

        foreach (var amount in new[] { 0m, -10m })
        {
            (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
                world.Token, HandEntryHttp.CashEntry(route, world.AccountId, amount, BookedAt))))["Amount"]
                .ShouldBe(["Amount must be greater than 0."]);
        }
    }

    [Test]
    public async Task CloseOut_OfThePositiveCashSum_BooksMinusIt_AndLeavesTheAccountAt0()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, Opening(world, 25.00m)));

        var response = await HandEntryHttp.PostAsync(world.Token, CloseOut(world, 25.00m));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("CloseOut");
        Legs(item.RootElement).ShouldBe([("Principal", -25.00m, null)]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(0m);
    }

    [Test]
    public async Task CloseOut_OfAnotherAmount_OrOnAnEmptyAccount_IsRefused()
    {
        var world = await WorldAsync("NZD", "NZD");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, CloseOut(world, 1m))))[string.Empty]
            .ShouldBe(["CloseOut must bring the cash balance to zero."]);
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, Opening(world, 25.00m)));

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, CloseOut(world, 24.99m))))[string.Empty]
            .ShouldBe(["CloseOut must bring the cash balance to zero."]);
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(25.00m);
    }

    [Test]
    public async Task OpeningHoldings_OpensEachInstrument_AtItsCost_WithNoCash()
    {
        var world = await WorldAsync("NZD", "NZD");
        var second = await CustodialHttp.CreateInstrumentAsync(world.Token, "SPK", "NZD", price: null);

        var response = await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.OpeningHoldings(
            world.AccountId, BookedAt, (world.InstrumentId, 100m, 2500.00m), (second, 10m, 0m)));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("OpeningHoldings");
        TransactionJson.CashLegs(item.RootElement).ShouldBeEmpty();
        TransactionJson.SecurityLegs(item.RootElement).Count.ShouldBe(2);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((100m, 2500.00m));
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, second)).ShouldBe((10m, 0m));
    }

    [Test]
    public async Task OpeningHoldings_KeepsTheKeysOfItsLegs()
    {
        var world = await WorldAsync("NZD", "NZD");

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt))))["Security"]
            .ShouldBe(["Security must contain at least one leg."]);
        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt, (world.InstrumentId, 0m, -1m))));
        errors.ShouldContainKey("Security[0].Quantity");
        errors.ShouldContainKey("Security[0].Cost");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt, (world.InstrumentId, 1m, 1m))));
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.OpeningHoldings(
            world.AccountId, "2026-01-02T00:00:00Z", (world.InstrumentId, 1m, 1m)))))["Security"]
            .ShouldBe(["OpeningHoldings must be the first security activity for that instrument."]);
        await TradeRouteTests.DisableInstrumentAsync(world.InstrumentId);
        var other = await CustodialHttp.CreateInstrumentAsync(world.Token, "OTH", "NZD", price: null);
        await TradeRouteTests.DisableInstrumentAsync(other);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.OpeningHoldings(
            world.AccountId, BookedAt, (other, 1m, 1m)))))["Security"].ShouldBe(["Instrument is disabled."]);
    }

    [Test]
    public async Task OpeningHoldings_WithAnotherTenantsInstrument_Returns404()
    {
        var north = await WorldAsync("NZD", "NZD");
        var south = await WorldAsync("NZD", "NZD", tenantCode: "south-advisory");

        (await HandEntryHttp.PostAsync(north.Token, HandEntryHttp.OpeningHoldings(
            north.AccountId, BookedAt, (south.InstrumentId, 1m, 1m)))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CustodialHttp.TransactionCountAsync(north.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task AMemberTheBodyDoesNotHave_Returns400BadRequest_InsideALegToo()
    {
        var world = await WorldAsync("NZD", "NZD");
        var withPrice = HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt);
        withPrice["security"] = new[] { new { instrumentId = world.InstrumentId, quantity = 1m, cost = 1m, price = 1m } };
        var withRatio = HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt);
        withRatio["security"] = new[] { new { instrumentId = world.InstrumentId, quantity = 1m, cost = 1m, ratio = 1m } };
        var withAmount = HandEntryHttp.OpeningHoldings(world.AccountId, BookedAt, (world.InstrumentId, 1m, 1m));
        withAmount["amount"] = 10m;
        var openingWithType = Opening(world, 10m);
        openingWithType["type"] = "Opening";
        var closeOutWithCurrency = CloseOut(world, 10m);
        closeOutWithCurrency["currency"] = "NZD";

        foreach (var body in new[] { withPrice, withRatio, withAmount, openingWithType, closeOutWithCurrency })
        {
            await CashEntryRouteTests.AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, body));
        }

        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix()
    {
        var world = await WorldAsync("NZD", "NZD");
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");

        foreach (var (body, message) in new (HandEntryBody, string)[]
                 {
                     (HandEntryHttp.CashEntry(HandEntryHttp.OpeningPath, custodial, 10m), OpeningMessage),
                     (HandEntryHttp.OpeningHoldings(custodial, null, (world.InstrumentId, 1m, 1m)), OpeningMessage),
                     (HandEntryHttp.CashEntry(HandEntryHttp.CloseOutPath, custodial, 10m), CustodyRules.CloseOutMessage)
                 })
        {
            var key = Guid.NewGuid();
            (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, body, key)))["AccountId"]
                .ShouldBe([message]);
            (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        }
    }

    [Test]
    public async Task IdempotencyKey_ReplaysTheId_AndRefusesAnotherRoute()
    {
        var world = await WorldAsync("NZD", "NZD");
        var key = Guid.NewGuid();

        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, Opening(world, 25m), key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, Opening(world, 25m), key))).ShouldBe(first);
        (await HandEntryHttp.PostAsync(world.Token, CloseOut(world, 25m), key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    private static HandEntryBody Opening(World world, decimal amount, string bookedAt = BookedAt) =>
        HandEntryHttp.CashEntry(HandEntryHttp.OpeningPath, world.AccountId, amount, bookedAt);

    private static HandEntryBody CloseOut(World world, decimal amount) =>
        HandEntryHttp.CashEntry(HandEntryHttp.CloseOutPath, world.AccountId, amount, "2026-12-01T00:00:00Z");
}
