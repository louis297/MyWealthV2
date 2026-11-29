using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerReplays;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.PostedBeforeTheEntryCheck;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Valuations;

/// <summary>
/// Cost-on-a-past-day R1–R20: the cost of the day, the average cost and the unrealised gain on each holding of
/// <c>GET /accounts/{id}/valuation?date=</c>, with the worked examples of §1.1 on External USD accounts.
/// </summary>
[Parallelizable]
public class GetAccountValuationCostTests : TestBase
{
    private static DateOnly Day(int month, int day) => new(2026, month, day);

    /// <summary>Example 1 read on 31 March: each day of the table, after the reverse of A5 restated A6.</summary>
    [Test]
    public async Task Example1_EachDay_ShowsTheCostOfTheHoldingOfThatDay()
    {
        var world = await Example1Async();

        (await LedgerReplayHttp.LegCostAsync(world.A6)).ShouldBe(-585m);
        var days = new (int Day, decimal Quantity, decimal Cost, decimal Average, decimal MarketValue, decimal Gain)[]
        {
            (9, 200m, 2_600m, 13.00m, 2_800.00m, 200.00m),
            (12, 160m, 2_080m, 13.00m, 2_480.00m, 400.00m),
            (17, 320m, 2_080m, 6.50m, 2_528.00m, 448.00m),
            (20, 350m, 2_380m, 6.80m, 2_835.00m, 455.00m),
            (25, 260m, 1_768m, 6.80m, 2_080.00m, 312.00m),
            (30, 230m, 1_495m, 6.50m, 1_886.00m, 391.00m)
        };
        foreach (var expected in days)
        {
            var line = Holding(await ReadAsync(world.Token, world.AccountId, Day(3, expected.Day)), "PPP");
            var because = $"March {expected.Day}";
            line.GetProperty("quantity").GetDecimal().ShouldBe(expected.Quantity, because);
            line.GetProperty("costStatus").GetString().ShouldBe("Known", because);
            line.GetProperty("cost").GetDecimal().ShouldBe(expected.Cost, because);
            line.GetProperty("costCurrency").GetString().ShouldBe("USD", because);
            line.GetProperty("averageCost").GetDecimal().ShouldBe(expected.Average, because);
            line.GetProperty("marketValue").GetDecimal().ShouldBe(expected.MarketValue, because);
            line.GetProperty("unrealisedGain").GetDecimal().ShouldBe(expected.Gain, because);
        }
    }

    /// <summary>§8.1: the PPP line of 25 March.</summary>
    [Test]
    public async Task Example1_On25March_HasTheItemOf81()
    {
        var world = await Example1Async();

        var line = Holding(await ReadAsync(world.Token, world.AccountId, Day(3, 25)), "PPP");

        line.EnumerateObject().Select(property => property.Name).ShouldBe([
            "instrumentId", "symbol", "name", "quantity", "ledgerQuantity", "status", "price", "marketValue", "fx", "value",
            "costStatus", "cost", "costCurrency", "averageCost", "unrealisedGain"
        ]);
        line.GetProperty("instrumentId").GetGuid().ShouldBe(world.Ppp);
        (line.GetProperty("quantity").GetDecimal(), line.GetProperty("ledgerQuantity").GetDecimal()).ShouldBe((260m, 260m));
        line.GetProperty("status").GetString().ShouldBe("Valued");
        (line.GetProperty("marketValue").GetDecimal(), line.GetProperty("value").GetDecimal()).ShouldBe((2_080.00m, 2_080.00m));
        line.GetProperty("fx").ValueKind.ShouldBe(JsonValueKind.Null);
        line.GetProperty("costStatus").GetString().ShouldBe("Known");
        line.GetProperty("cost").GetDecimal().ShouldBe(1_768.00m);
        line.GetProperty("costCurrency").GetString().ShouldBe("USD");
        line.GetProperty("averageCost").GetDecimal().ShouldBe(6.80m);
        line.GetProperty("unrealisedGain").GetDecimal().ShouldBe(312.00m);
    }

    /// <summary>R11, R16: today's date is the walk of now, which equals the <c>Holdings</c> row; the price of 30 March
    /// is too old, so the line has its cost and no gain.</summary>
    [Test]
    public async Task Today_GivesTheCostOfTheHoldingsRow()
    {
        var world = await Example1Async();

        var line = Holding(await ReadAsync(world.Token, world.AccountId, Today), "PPP");

        var row = (await LedgerReplayHttp.HoldingAsync(world.AccountId, world.Ppp)).ShouldNotBeNull();
        row.ShouldBe((230m, 1_495m));
        line.GetProperty("status").GetString().ShouldBe("StalePrice");
        line.GetProperty("costStatus").GetString().ShouldBe("Known");
        (line.GetProperty("quantity").GetDecimal(), line.GetProperty("cost").GetDecimal()).ShouldBe((row.Quantity, row.Cost));
        line.GetProperty("averageCost").GetDecimal().ShouldBe(6.50m);
        line.GetProperty("unrealisedGain").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    /// <summary>R1: the Customer reads the cost fields on their own Account.</summary>
    [Test]
    public async Task TheCustomer_SeesTheCostFields()
    {
        var world = await Example1Async();
        var customerTokens = await TestApp.IssueAccessTokenAsync(world.Customer);

        var line = Holding(await ReadAsync(customerTokens.AccessToken, world.AccountId, Day(3, 25)), "PPP");

        CostFigures(line).ShouldBe((260m, 1_768.00m, 6.80m, 2_080.00m, 312.00m));
    }

    /// <summary>Example 2, R12: a backdated entry changes the cost of every later day on an External account.</summary>
    [Test]
    public async Task Example2_ABackdatedBuy_ChangesTheCostOf13April()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var qqq = await CustodialHttp.CreateInstrumentAsync(token, "QQQ", "USD", price: null);
        await PostAsync(token, Cash(accountId, "TransferIn", 10_000.00m, "2026-04-01T01:00:00Z"));
        await PostAsync(token, Trade(accountId, "Buy", qqq, 100m, 10.00m, "2026-04-02T01:00:00Z"));
        var b2 = await PostAsync(token, Trade(accountId, "Sell", qqq, 40m, 15.00m, "2026-04-10T01:00:00Z"));
        await AddPriceAsync(qqq, "USD", Day(4, 13), 15.20m);

        var before = Holding(await ReadAsync(token, accountId, Day(4, 13)), "QQQ");
        await PostAsync(token, Trade(accountId, "Buy", qqq, 100m, 16.00m, "2026-04-06T01:00:00Z"));
        var after = Holding(await ReadAsync(token, accountId, Day(4, 13)), "QQQ");

        CostFigures(before).ShouldBe((60m, 600m, 10.00m, 912.00m, 312.00m));
        CostFigures(after).ShouldBe((160m, 2_080m, 13.00m, 2_432.00m, 352.00m));
        (await LedgerReplayHttp.LegCostAsync(b2)).ShouldBe(-520m);
    }

    /// <summary>Example 4, R10: a history that cannot be walked has no cost, and the valuation stays complete.</summary>
    [Test]
    public async Task Example4_AWalkFault_GivesNoCost_AndTheValuationIsComplete()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var sss = await CustodialHttp.CreateInstrumentAsync(token, "SSS", "USD", price: null);
        await InsertSecurityAsync(accountId, "StockIn", sss, 50m, "2026-06-10T01:00:00Z", cost: 500m);
        await InsertSecurityAsync(accountId, "StockOut", sss, 20m, "2026-06-01T01:00:00Z");
        await AddPriceAsync(sss, "USD", Day(6, 5), 10.00m);
        await AddPriceAsync(sss, "USD", Day(6, 12), 11.00m);

        var friday5 = Holding(await ReadAsync(token, accountId, Day(6, 5)), "SSS");
        var friday12 = await ReadAsync(token, accountId, Day(6, 12));

        (friday5.GetProperty("status").GetString(), friday5.GetProperty("quantity").GetDecimal()).ShouldBe(("NegativeQuantity", -20m));
        AssertNoCost(friday5, "WalkFault");
        var line = Holding(friday12, "SSS");
        (line.GetProperty("status").GetString(), line.GetProperty("value").GetDecimal()).ShouldBe(("Valued", 330.00m));
        AssertNoCost(line, "WalkFault");
        (friday12.GetProperty("complete").GetBoolean(), friday12.GetProperty("unvaluedCount").GetInt32()).ShouldBe((true, 0));
    }

    /// <summary>The account of example 1 read on 31 March: A1…A6 in the order of their dates, then the reverse of A5,
    /// whose Reversal is moved to 27 March 01:00.</summary>
    internal static async Task<Example1World> Example1Async()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Held elsewhere", "Brokerage", "USD");
        var ppp = await CustodialHttp.CreateInstrumentAsync(token, "PPP", "USD", price: null);
        await PostAsync(token, Cash(accountId, "TransferIn", 10_000.00m, "2026-03-01T01:00:00Z"));
        await PostAsync(token, Trade(accountId, "Buy", ppp, 100m, 10.00m, "2026-03-02T01:00:00Z"));
        await PostAsync(token, Trade(accountId, "Buy", ppp, 100m, 16.00m, "2026-03-05T01:00:00Z"));
        await PostAsync(token, Trade(accountId, "Sell", ppp, 40m, 15.00m, "2026-03-10T01:00:00Z"));
        await PostAsync(token, Split(accountId, ppp, 320m, "2026-03-16T01:00:00Z"));
        var a5 = await PostAsync(token, StockIn(accountId, ppp, 30m, 300m, "2026-03-18T01:00:00Z"));
        var a6 = await PostAsync(token, Trade(accountId, "Sell", ppp, 90m, 8.00m, "2026-03-24T01:00:00Z"));
        var a7 = await CustodialHttp.ReadIdAsync(await CustodialHttp.ReverseAsync(token, a5));
        await SetBookedAtAsync(a7, new DateTimeOffset(2026, 3, 27, 1, 0, 0, TimeSpan.Zero));

        foreach (var (day, price) in new[] { (9, 14.00m), (12, 15.50m), (17, 7.90m), (20, 8.10m), (25, 8.00m), (30, 8.20m) })
        {
            await AddPriceAsync(ppp, "USD", Day(3, day), price);
        }

        return new Example1World(customer, token, accountId, ppp, a6);
    }

    internal sealed record Example1World(User Customer, string Token, Guid AccountId, Guid Ppp, Guid A6);

    private static Dictionary<string, object?> StockIn(Guid accountId, Guid instrumentId, decimal quantity, decimal cost, string bookedAt) => new()
    {
        ["accountId"] = accountId,
        ["type"] = "StockIn",
        ["bookedAt"] = bookedAt,
        ["security"] = new[] { new { instrumentId, quantity, cost } }
    };

    private static (decimal Quantity, decimal Cost, decimal Average, decimal MarketValue, decimal Gain) CostFigures(JsonElement line)
    {
        line.GetProperty("costStatus").GetString().ShouldBe("Known");
        return (
            line.GetProperty("quantity").GetDecimal(),
            line.GetProperty("cost").GetDecimal(),
            line.GetProperty("averageCost").GetDecimal(),
            line.GetProperty("marketValue").GetDecimal(),
            line.GetProperty("unrealisedGain").GetDecimal());
    }

    internal static void AssertNoCost(JsonElement line, string status)
    {
        line.GetProperty("costStatus").GetString().ShouldBe(status);
        foreach (var name in new[] { "cost", "costCurrency", "averageCost", "unrealisedGain" })
        {
            line.GetProperty(name).ValueKind.ShouldBe(JsonValueKind.Null, name);
        }
    }
}
