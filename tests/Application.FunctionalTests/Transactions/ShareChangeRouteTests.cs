using System.Net;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R18: <c>POST /transactions/split</c>, <c>/bonus</c> and <c>/scrip</c> take the Instrument
/// and the new total quantity of the holding from <c>bookedAt</c>; the total cost does not change.
/// </summary>
[Parallelizable]
public class ShareChangeRouteTests : TestBase
{
    private const string BookedAt = "2026-10-15T00:00:00Z";
    private const string CorporateActionMessage = "Corporate actions cannot be entered by hand on a Custodial account.";

    private static readonly object[] Routes =
    [
        new object[] { HandEntryHttp.SplitPath, "Split" },
        new object[] { HandEntryHttp.BonusPath, "Bonus" },
        new object[] { HandEntryHttp.ScripPath, "Scrip" }
    ];

    [TestCaseSource(nameof(Routes))]
    public async Task NoBearer_Returns401Not302_AndACustomer_Returns403(string route, string _)
    {
        var world = await HeldAsync();
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);
        var body = HandEntryHttp.ShareChange(route, world.AccountId, world.InstrumentId, 400m, BookedAt);

        var anonymous = await HandEntryHttp.PostAsync(null, body);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await HandEntryHttp.PostAsync(customer.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCaseSource(nameof(Routes))]
    public async Task TheNewTotal_IsTheHoldingFromBookedAt_AndTheTotalCostStays(string route, string type)
    {
        var world = await HeldAsync();

        var response = await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.ShareChange(route, world.AccountId, world.InstrumentId, 400m, BookedAt));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe(type);
        item.RootElement.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        TransactionJson.CashLegs(item.RootElement).ShouldBeEmpty();
        var leg = TransactionJson.SecurityLegs(item.RootElement).ShouldHaveSingleItem();
        (leg.GetProperty("quantity").GetDecimal(), leg.GetProperty("cost").GetDecimal()).ShouldBe((300m, 0m));
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((400m, 2500.00m));
    }

    [Test]
    public async Task AQuantityNotAbove0_Returns400AtQuantity_AndADisabledInstrument_AtInstrumentId()
    {
        var world = await HeldAsync();

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.ShareChange(
            HandEntryHttp.SplitPath, world.AccountId, world.InstrumentId, 0m, BookedAt)))).ShouldContainKey("Quantity");
        await TradeRouteTests.DisableInstrumentAsync(world.InstrumentId);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.ShareChange(
            HandEntryHttp.BonusPath, world.AccountId, world.InstrumentId, 2m, BookedAt))))["InstrumentId"]
            .ShouldBe(["Instrument is disabled."]);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [TestCase("cost", 10)]
    [TestCase("ratio", 2)]
    [TestCase("price", 10)]
    [TestCase("type", "Split")]
    [TestCase("amount", 10)]
    [TestCase("security", "[]")]
    public async Task AMemberTheBodyDoesNotHave_Returns400BadRequest(string member, object value)
    {
        var world = await HeldAsync();
        var body = HandEntryHttp.ShareChange(HandEntryHttp.ScripPath, world.AccountId, world.InstrumentId, 400m, BookedAt);
        body[member] = value is "[]" ? Array.Empty<object>() : value;

        await CashEntryRouteTests.AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, body));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [TestCaseSource(nameof(Routes))]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix(string route, string _)
    {
        var world = await HeldAsync();
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var key = Guid.NewGuid();

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.ShareChange(route, custodial, world.InstrumentId, 2m, null), key));

        errors["AccountId"].ShouldBe([CorporateActionMessage]);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    [Test]
    public async Task IdempotencyKey_ReplaysTheId_AndRefusesAnotherShareChangeRoute()
    {
        var world = await HeldAsync();
        var key = Guid.NewGuid();
        var split = HandEntryHttp.ShareChange(HandEntryHttp.SplitPath, world.AccountId, world.InstrumentId, 400m, BookedAt);

        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, split, key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, split, key))).ShouldBe(first);
        var bonus = HandEntryHttp.ShareChange(HandEntryHttp.BonusPath, world.AccountId, world.InstrumentId, 400m, BookedAt);
        (await HandEntryHttp.PostAsync(world.Token, bonus, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    /// <summary>An External account holding 100 at a cost of 2,500.00 from 2 October.</summary>
    private static async Task<World> HeldAsync()
    {
        var world = await WorldAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.StockIn(
            world.AccountId, world.InstrumentId, 100m, 2500.00m, "2026-10-02T00:00:00Z")));
        return world;
    }
}
