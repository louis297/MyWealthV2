using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Transactions.ExternalDividendTests;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Transaction-create-routes R14, R15: <c>POST /transactions/buy</c> and <c>/sell</c> take the Instrument, the quantity
/// and the caller's price, fee and FX rate at the top level, and post what the shared route posted.
/// </summary>
[Parallelizable]
public class TradeRouteTests : TestBase
{
    private const string BookedAt = "2026-11-17T22:30:00Z";

    [TestCase(HandEntryHttp.BuyPath)]
    [TestCase(HandEntryHttp.SellPath)]
    public async Task NoBearer_Returns401Not302_AndACustomer_Returns403(string route)
    {
        var world = await FundedAsync("NZD", "NZD");
        var customer = await TestApp.IssueAccessTokenAsync(world.Customer);
        var body = HandEntryHttp.Trade(route, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt);

        var anonymous = await HandEntryHttp.PostAsync(null, body);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await HandEntryHttp.PostAsync(customer.AccessToken, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task Buy_PostsTheCallersPriceAndFee_WithALocation()
    {
        var world = await FundedAsync("NZD", "NZD");

        var response = await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 100m, 2.345m, BookedAt, fee: 15.00m));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        var root = item.RootElement;
        root.GetProperty("type").GetString().ShouldBe("Buy");
        root.GetProperty("source").GetProperty("kind").GetString().ShouldBe("Manual");
        TransactionJson.CashLegs(root)
            .Select(leg => (leg.GetProperty("role").GetString(), leg.GetProperty("amount").GetDecimal()))
            .ShouldBe([("Principal", -234.5000m), ("Fee", -15.0000m)], ignoreOrder: true);
        var security = TransactionJson.SecurityLegs(root).ShouldHaveSingleItem();
        security.GetProperty("quantity").GetDecimal().ShouldBe(100m);
        security.GetProperty("cost").GetDecimal().ShouldBe(249.5000m);
        root.GetProperty("fx").ValueKind.ShouldBe(JsonValueKind.Null);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((100m, 249.5000m));
    }

    [Test]
    public async Task Sell_ReleasesTheAverageCostOfTheHoldingAtTheEntrysPlace()
    {
        var world = await FundedAsync("NZD", "NZD");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 100m, 2.345m, BookedAt, fee: 15.00m)));

        var response = await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.SellPath, world.AccountId, world.InstrumentId, 40m, 2.50m, "2026-11-18T22:30:00Z"));

        var id = await CustodialHttp.ReadIdAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/transactions/{id}");
        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        item.RootElement.GetProperty("type").GetString().ShouldBe("Sell");
        TransactionJson.CashLegs(item.RootElement).ShouldHaveSingleItem().GetProperty("amount").GetDecimal()
            .ShouldBe(100.0000m);
        TransactionJson.SecurityLegs(item.RootElement).Single().GetProperty("cost").GetDecimal().ShouldBe(-99.8000m);
        (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((60m, 149.7000m));
    }

    [Test]
    public async Task AcrossCurrencies_TheCallersRate_IsTheFxDetail()
    {
        var world = await FundedAsync("NZD", "USD");

        var id = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 10m, 187.42m, BookedAt, fee: 4.95m, fxRate: 1.69147m)));

        using var item = await CustodialHttp.GetTransactionAsync(world.Token, id);
        var fx = item.RootElement.GetProperty("fx");
        (fx.GetProperty("baseCurrency").GetString(), fx.GetProperty("quoteCurrency").GetString(),
                fx.GetProperty("rate").GetDecimal(), fx.GetProperty("rateAsOfDate").GetString())
            .ShouldBe(("USD", "NZD", 1.69147m, "2026-11-17"));
        (await FxConversionTests.FxDetailAsync(id)).ShouldBe(("USD", "NZD", 1.69147m, new DateOnly(2026, 11, 17), "Caller"));
    }

    [Test]
    public async Task IdempotencyKey_ReplaysTheId_AndRefusesAnotherBodyOrTheOtherSide()
    {
        var world = await FundedAsync("NZD", "NZD");
        var buy = HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt);
        var key = Guid.NewGuid();

        var first = await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, buy, key));
        (await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(world.Token, buy, key))).ShouldBe(first);
        var other = HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2.01m, BookedAt);
        (await HandEntryHttp.PostAsync(world.Token, other, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var sell = HandEntryHttp.Trade(HandEntryHttp.SellPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt);
        (await HandEntryHttp.PostAsync(world.Token, sell, key)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(2);
    }

    [Test]
    public async Task TenantAdminOmitsTenantId_SystemAdminMustSendIt()
    {
        var world = await FundedAsync("NZD", "NZD");
        var withTenant = HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt);
        withTenant["tenantId"] = world.TenantPublicId;
        var system = await AccountHttp.SignInSystemAdmin();

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, withTenant))).ShouldContainKey("TenantId");
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(system.AccessToken, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt)))).ShouldContainKey("TenantId");
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(system.AccessToken, withTenant));
    }

    [Test]
    public async Task Price_IsRequired_AboveZero_WithAtMost8DecimalPlaces_AtPrice()
    {
        var world = await FundedAsync("NZD", "NZD");
        HandEntryBody Buy(decimal? price) =>
            HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, price, BookedAt);
        var key = Guid.NewGuid();

        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, Buy(null), key)))["Price"]
            .ShouldBe(["Price is required on an External account. Enter the executed price."]);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, Buy(0m))))["Price"]
            .ShouldBe(["Price must be greater than 0."]);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, Buy(1.123456789m))))["Price"]
            .ShouldBe(["Price can have at most 8 decimal places."]);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task AQuantityNotAbove0_Returns400AtQuantity(decimal quantity)
    {
        var world = await FundedAsync("NZD", "NZD");

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.SellPath, world.AccountId, world.InstrumentId, quantity, 2m, BookedAt)));

        errors.ShouldContainKey("Quantity");
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [Test]
    public async Task ADisabledInstrument_Returns400AtInstrumentId()
    {
        var world = await FundedAsync("NZD", "NZD");
        await DisableInstrumentAsync(world.InstrumentId);

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt)));

        errors["InstrumentId"].ShouldBe(["Instrument is disabled."]);
        errors.ShouldNotContainKey("Security");
    }

    [Test]
    public async Task FeeAndFxRate_KeepTheirKeys()
    {
        var world = await FundedAsync("NZD", "USD");

        var withoutRate = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt, fee: 1.005m)));

        withoutRate["FxRate"].ShouldBe(["FxRate is required when the instrument currency differs from the account currency."]);
        withoutRate["Fee"].ShouldBe(["Fee can have at most 2 decimal places."]);
        (await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(world.Token, HandEntryHttp.Trade(
            HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt, fee: -1m, fxRate: 1.5m))))["Fee"]
            .ShouldBe(["Fee cannot be negative."]);
    }

    [TestCase("type", "Buy")]
    [TestCase("amount", 10)]
    [TestCase("cost", 10)]
    [TestCase("currency", "NZD")]
    [TestCase("ratio", 2)]
    [TestCase("taxes", "[]")]
    [TestCase("security", "[]")]
    public async Task AMemberTheBodyDoesNotHave_Returns400BadRequest(string member, object value)
    {
        var world = await FundedAsync("NZD", "NZD");
        var body = HandEntryHttp.Trade(HandEntryHttp.BuyPath, world.AccountId, world.InstrumentId, 1m, 2m, BookedAt);
        body[member] = value is "[]" ? Array.Empty<object>() : value;

        await CashEntryRouteTests.AssertBadRequestAsync(await HandEntryHttp.PostAsync(world.Token, body));
        (await CustodialHttp.TransactionCountAsync(world.AccountId)).ShouldBe(1);
    }

    [TestCase(HandEntryHttp.BuyPath)]
    [TestCase(HandEntryHttp.SellPath)]
    public async Task ACustodialAccount_Returns400AtAccountId_WithTheMessageOfTheMatrix(string route)
    {
        var world = await FundedAsync("NZD", "NZD");
        var custodial = await CustodialHttp.OpenCustodialAsync(world.Token, world.Customer.PublicId, currency: "NZD");
        var key = Guid.NewGuid();

        var errors = await CustodialHttp.ErrorsAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.Trade(route, custodial, world.InstrumentId, 1m, 2m, null), key));

        errors["AccountId"].ShouldBe([MyWealthV2.Domain.Custody.CustodyRules.TradeMessage]);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
    }

    /// <summary>The world of <see cref="ExternalDividendTests.WorldAsync"/> with 100,000 in the Account.</summary>
    internal static async Task<World> FundedAsync(string accountCurrency, string quoteCurrency, string tenantCode = "north-advisory")
    {
        var world = await WorldAsync(accountCurrency, quoteCurrency, symbol: "VTI", tenantCode: tenantCode);
        await CustodialHttp.ReadIdAsync(await HandEntryHttp.PostAsync(
            world.Token, HandEntryHttp.TransferIn(world.AccountId, 100000m, "2026-01-02T00:00:00Z")));
        return world;
    }

    internal static async Task DisableInstrumentAsync(Guid instrumentId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var instrument = await db.Instruments.IgnoreQueryFilters().SingleAsync(row => row.PublicId == instrumentId);
        instrument.Disable();
        await db.SaveChangesAsync();
    }
}
