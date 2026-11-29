using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Reverse-in-any-order R4, R8–R12, R18–R21, R27: a hand reverse of a Transaction with a security leg is judged by the
/// history it leaves, not by what was written last, and ends with a ledger replay of each of its holdings (examples 1
/// to 4).
/// </summary>
[Parallelizable]
public class ReverseAnyOrderTests : TestBase
{
    private const string DependsMessage =
        "A later transaction on this holding, booked on {0} (UTC), depends on this one. Reverse that transaction first.";

    [Test]
    public async Task Example1_TheReverseOfP1_RestatesP3_WithTheRecord_AndAStockInThenReads10At100()
    {
        var (tenant, token, account, jjj) = await WorldAsync("G1", "JJJ");
        var p1 = await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        var p3 = await PostAsync(token, Security(account, "StockOut", jjj, 100m, "2026-02-04T01:00:00Z"));

        var q1 = await CreatedAsync(await CustodialHttp.ReverseAsync(token, p1));

        (await LegCostAsync(p3)).ShouldBe(-2000m);
        (await HoldingAsync(account, jjj)).ShouldBeNull();
        var record = (await RecordsAsync(tenant.Id)).ShouldHaveSingleItem();
        record.ShouldSatisfyAllConditions(
            row => row.Cause.ShouldBe("Reversal"),
            row => row.CauseTransactionId.ShouldBe(q1),
            row => row.RanByUserId.ShouldNotBeNull(),
            row => row.Quantity.ShouldBe(0m),
            row => row.CostBefore.ShouldBe(500m),
            row => row.CostAfter.ShouldBe(0m),
            row => row.ProjectionQuantityBefore.ShouldBe(100m),
            row => row.ProjectionCostBefore.ShouldBe(1500m),
            row => row.RestatedLegs.ShouldBe(1));
        (await LegRowsAsync(p3)).ShouldBe([(-1500m, -2000m)]);

        await PostAsync(token, Security(account, "StockIn", jjj, 10m, "2026-02-06T01:00:00Z", cost: 100m));
        (await HoldingAsync(account, jjj)).ShouldBe((10m, 100m));
    }

    [Test]
    public async Task Example1_WithACostOf100OnP2_LegsThatSumTo0AtMinus450_AreRestatedTo0At0()
    {
        var (tenant, token, account, jjj) = await WorldAsync("G1", "JJJ");
        var p1 = await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-03T01:00:00Z", cost: 100m));
        var p3 = await PostAsync(token, Security(account, "StockOut", jjj, 100m, "2026-02-04T01:00:00Z"));
        (await LegCostAsync(p3)).ShouldBe(-550m);

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, p1));

        (await LegCostAsync(p3)).ShouldBe(-100m);
        (await HoldingAsync(account, jjj)).ShouldBeNull();
        var record = (await RecordsAsync(tenant.Id)).ShouldHaveSingleItem();
        (record.CostBefore, record.CostAfter, record.ProjectionQuantityBefore, record.ProjectionCostBefore)
            .ShouldBe((-450m, 0m, (decimal?)100m, (decimal?)550m));
    }

    [Test]
    public async Task Example2_TheReverseOfA2_RestatesA4AndA5_AndTheItemOfTheReversalCarriesLedgerReplay()
    {
        var world = await Example2Async();

        var x1 = await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.A["A2"]));

        (await LegCostAsync(world.A["A4"])).ShouldBe(-640m);
        (await LegCostAsync(world.A["A5"])).ShouldBe(-480m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((30m, 480m));
        (await CustodialHttp.CashBalanceAsync(world.Token, world.AccountId)).ShouldBe(4420m);
        var record = (await RecordsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        record.ShouldSatisfyAllConditions(
            row => row.CauseTransactionId.ShouldBe(x1),
            row => row.Quantity.ShouldBe(30m),
            row => row.CostBefore.ShouldBe(690m),
            row => row.CostAfter.ShouldBe(480m),
            row => row.ProjectionQuantityBefore.ShouldBe(130m),
            row => row.ProjectionCostBefore.ShouldBe(1690m),
            row => row.RestatedLegs.ShouldBe(2));

        using var item = await CustodialHttp.GetTransactionAsync(world.Token, x1);
        var root = item.RootElement;
        root.GetProperty("type").GetString().ShouldBe("Reversal");
        root.GetProperty("originalTransactionId").GetGuid().ShouldBe(world.A["A2"]);
        var leg = root.GetProperty("security").EnumerateArray().ShouldHaveSingleItem();
        (leg.GetProperty("quantity").GetDecimal(), leg.GetProperty("cost").GetDecimal()).ShouldBe((-100m, -1000m));
        leg.GetProperty("restated").ValueKind.ShouldBe(JsonValueKind.Null);
        root.GetProperty("ledgerReplay").GetProperty("restatedLegs").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task Example2_TheReverseOfA4_RestatesNothing_AndWritesNoRecord()
    {
        var world = await Example2Async();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.A["A4"]));

        (await LegCostAsync(world.A["A5"])).ShouldBe(-390m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((170m, 2210m));
        (await ReplayCountAsync(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task Example2_NothingButTheCostOfTheRestatedLegsChanges_AndTheLedgerCheckAgrees()
    {
        var world = await Example2Async();
        var other = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "Other", "Brokerage", "USD");
        var deposit = await PostAsync(world.Token, Cash(other, "TransferIn", 10m, "2026-03-01T01:00:00Z"));
        var outbox = await OutboxCountAsync();
        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, deposit));
        var plainReverse = await OutboxCountAsync() - outbox;
        // The original's header gains its Reversal; every other Transaction keeps its header, cash and quantities.
        Guid[] others = [world.A["A1"], world.A["A3"], world.A["A4"], world.A["A5"]];
        var facts = await FactsAsync(others);
        outbox = await OutboxCountAsync();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.A["A2"]));

        (await FactsAsync(others)).ShouldBe(facts);
        (await OutboxCountAsync() - outbox).ShouldBe(plainReverse);
        var check = await ReadAsync(world.Tenant.PublicId);
        check.GetProperty("agrees").GetBoolean().ShouldBeTrue();
        HoldingRows(check).ShouldBeEmpty();
    }

    [Test]
    public async Task Example2_AReplayOfTheIdempotencyKey_ReturnsTheIdAndAddsNoRecord()
    {
        var world = await Example2Async();
        var key = Guid.NewGuid();

        var first = await CreatedAsync(await ReverseWithKeyAsync(world.Token, world.A["A2"], key));
        var again = await CreatedAsync(await ReverseWithKeyAsync(world.Token, world.A["A2"], key));

        again.ShouldBe(first);
        (await ReplayCountAsync(world.Tenant.Id)).ShouldBe(1);
        (await LegCostAsync(world.A["A4"])).ShouldBe(-640m);
    }

    [Test]
    public async Task Example3_TheReverseOfV2_Returns400WithTheDateOfV3_AndWritesNothing()
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.Tenant.Id);
        var key = Guid.NewGuid();

        var response = await ReverseWithKeyAsync(world.Token, world.V["V2"], key);

        (await RefusalAsync(response)).ShouldBe([string.Format(DependsMessage, "2026-05-10")]);
        (await TenantStateAsync(world.Tenant.Id)).ShouldBe(before);
        (await CustodialHttp.IdempotencyRecordExistsAsync(key)).ShouldBeFalse();
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((200m, 2200m));
    }

    [Test]
    public async Task Example3_TheReverseOfV4_Returns201_AndWritesNoRecord()
    {
        var world = await Example3Async();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.V["V4"]));

        (await ReplayCountAsync(world.Tenant.Id)).ShouldBe(0);
        (await LegCostAsync(world.V["V3"])).ShouldBe(-1000m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBeNull();
    }

    [Test]
    public async Task Example4_TheReverseOfW1_Returns400WithTheDateOfTheSplit()
    {
        var world = await Example4Async();
        var before = await TenantStateAsync(world.Tenant.Id);

        var response = await CustodialHttp.ReverseAsync(world.Token, world.W["W1"]);

        (await RefusalAsync(response)).ShouldBe([
            "A split, bonus or scrip booked on 2026-06-10 (UTC) set this holding to a stated quantity. Reverse it first, "
            + "reverse this transaction, then enter it again."
        ]);
        (await TenantStateAsync(world.Tenant.Id)).ShouldBe(before);
    }

    [Test]
    public async Task Example4_TheReverseOfW3_RestatesW4To150()
    {
        var world = await Example4Async();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.W["W3"]));

        (await LegCostAsync(world.W["W4"])).ShouldBe(-150m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((170m, 850m));
        var record = (await RecordsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (record.CostBefore, record.CostAfter).ShouldBe((772m, 850m));
    }

    [Test]
    public async Task Example4_TheReverseOfW2_ThenOfW1_RestatesW4To380_ThenTo540()
    {
        var world = await Example4Async();

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.W["W2"]));
        (await LegCostAsync(world.W["W4"])).ShouldBe(-380m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((120m, 1520m));

        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, world.W["W1"]));
        (await LegCostAsync(world.W["W4"])).ShouldBe(-540m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((20m, 360m));
        (await LegRowsAsync(world.W["W4"])).ShouldBe([(-228m, -380m), (-380m, -540m)]);
    }

    [Test]
    public async Task AnOpeningHoldingsWithTwoInstruments_OneOfWhichFailsTheCheck_Returns400_AndWritesNothingForEither()
    {
        var (tenant, token, account, vti) = await WorldAsync("G6", "VTI");
        var voo = await CustodialHttp.CreateInstrumentAsync(token, "VOO", "USD", price: null);
        var opening = await PostAsync(token, Opening(account, "2026-06-01T01:00:00Z", (vti, 100m, 1000m), (voo, 20m, 400m)));
        await PostAsync(token, Security(account, "StockOut", vti, 100m, "2026-06-03T01:00:00Z"));
        await PostAsync(token, Security(account, "StockIn", vti, 200m, "2026-06-05T01:00:00Z", cost: 2000m));
        var before = await TenantStateAsync(tenant.Id);

        var response = await CustodialHttp.ReverseAsync(token, opening);

        (await RefusalAsync(response)).ShouldBe([string.Format(DependsMessage, "2026-06-03")]);
        (await TenantStateAsync(tenant.Id)).ShouldBe(before);
        (await HoldingAsync(account, vti)).ShouldBe((200m, 2000m));
        (await HoldingAsync(account, voo)).ShouldBe((20m, 400m));
    }

    [Test]
    public async Task TheSameInstrumentOnAnotherAccount_IsNotRead()
    {
        var (tenant, token, customer, first, vti) = await WorldWithCustomerAsync("G7", "VTI");
        var second = await AccountHttp.OpenAccountAsync(token, customer, "G8", "Brokerage", "USD");
        var original = await PostAsync(token, Security(first, "StockIn", vti, 100m, "2026-06-01T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(first, "StockIn", vti, 50m, "2026-06-02T01:00:00Z", cost: 1000m));
        await PostAsync(token, Security(second, "StockIn", vti, 100m, "2026-06-05T01:00:00Z", cost: 1000m));
        var sale = await PostAsync(token, Security(second, "StockOut", vti, 100m, "2026-06-06T01:00:00Z"));

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, original));

        (await HoldingAsync(first, vti)).ShouldBe((50m, 1000m));
        (await LegCostAsync(sale)).ShouldBe(-1000m);
        (await HoldingAsync(second, vti)).ShouldBeNull();
        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task ReversedNewestFirst_StillWorks_AndWritesNoRecord()
    {
        var (tenant, token, account, jjj) = await WorldAsync("G1", "JJJ");
        var p1 = await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-02T01:00:00Z", cost: 1000m));
        var p2 = await PostAsync(token, Security(account, "StockIn", jjj, 100m, "2026-02-03T01:00:00Z", cost: 2000m));
        var p3 = await PostAsync(token, Security(account, "StockOut", jjj, 100m, "2026-02-04T01:00:00Z"));

        await CreatedAsync(await CustodialHttp.ReverseAsync(token, p3));
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, p2));
        await CreatedAsync(await CustodialHttp.ReverseAsync(token, p1));

        (await HoldingAsync(account, jjj)).ShouldBeNull();
        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
        await PostAsync(token, Security(account, "StockIn", jjj, 10m, "2026-02-06T01:00:00Z", cost: 100m));
        (await HoldingAsync(account, jjj)).ShouldBe((10m, 100m));
    }

    private static Task<HttpResponseMessage> ReverseWithKeyAsync(string token, Guid id, Guid key) =>
        TransactionHttp.Send(HttpMethod.Post, $"/transactions/{id}/reverse", token, idempotencyKey: key);

    private static async Task<(Tenant Tenant, string Token, Guid AccountId, Guid InstrumentId)> WorldAsync(
        string account,
        string symbol)
    {
        var (tenant, token, _, accountId, instrumentId) = await WorldWithCustomerAsync(account, symbol);
        return (tenant, token, accountId, instrumentId);
    }

    private static async Task<(Tenant Tenant, string Token, Guid CustomerId, Guid AccountId, Guid InstrumentId)> WorldWithCustomerAsync(
        string account,
        string symbol)
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var accountId = await AccountHttp.OpenAccountAsync(token, customer.PublicId, account, "Brokerage", "USD");
        var instrumentId = await CustodialHttp.CreateInstrumentAsync(token, symbol, "USD", price: null);
        return (tenant, token, customer.PublicId, accountId, instrumentId);
    }

    /// <summary>Example 2: A1…A5 on G2 / KKK.</summary>
    private static async Task<ExampleWorld> Example2Async()
    {
        var (tenant, token, customer, account, kkk) = await WorldWithCustomerAsync("G2", "KKK");
        var a = new Dictionary<string, Guid>
        {
            ["A1"] = await PostAsync(token, Cash(account, "TransferIn", 5000m, "2026-03-01T01:00:00Z")),
            ["A2"] = await PostAsync(token, Trade(account, "Buy", kkk, 100m, 10.00m, "2026-03-02T01:00:00Z")),
            ["A3"] = await PostAsync(token, Trade(account, "Buy", kkk, 100m, 16.00m, "2026-03-05T01:00:00Z")),
            ["A4"] = await PostAsync(token, Trade(account, "Sell", kkk, 40m, 15.00m, "2026-03-10T01:00:00Z")),
            ["A5"] = await PostAsync(token, Trade(account, "Sell", kkk, 30m, 14.00m, "2026-03-27T01:00:00Z"))
        };
        return new ExampleWorld(tenant, token, customer, account, kkk, a);
    }

    /// <summary>Example 3: V1…V5 on G3 / LLL.</summary>
    private static async Task<ExampleWorld> Example3Async()
    {
        var (tenant, token, customer, account, lll) = await WorldWithCustomerAsync("G3", "LLL");
        var v = new Dictionary<string, Guid>
        {
            ["V1"] = await PostAsync(token, Cash(account, "TransferIn", 3000m, "2026-05-01T01:00:00Z")),
            ["V2"] = await PostAsync(token, Trade(account, "Buy", lll, 100m, 10.00m, "2026-05-02T01:00:00Z")),
            ["V3"] = await PostAsync(token, Trade(account, "Sell", lll, 100m, 12.00m, "2026-05-10T01:00:00Z")),
            ["V4"] = await PostAsync(token, Trade(account, "Buy", lll, 200m, 11.00m, "2026-05-20T01:00:00Z")),
            ["V5"] = await PostAsync(token, Cash(account, "TransferIn", 4000m, "2026-05-25T01:00:00Z"))
        };
        return new ExampleWorld(tenant, token, customer, account, lll, v);
    }

    /// <summary>Example 4: W1…W4 on G4 / MMM.</summary>
    private static async Task<ExampleWorld> Example4Async()
    {
        var (tenant, token, customer, account, mmm) = await WorldWithCustomerAsync("G4", "MMM");
        var w = new Dictionary<string, Guid>
        {
            ["W1"] = await PostAsync(token, Security(account, "StockIn", mmm, 100m, "2026-06-02T01:00:00Z", cost: 1000m)),
            ["W2"] = await PostAsync(token, Split(account, mmm, 200m, "2026-06-10T01:00:00Z")),
            ["W3"] = await PostAsync(token, Security(account, "StockIn", mmm, 50m, "2026-06-20T01:00:00Z", cost: 900m)),
            ["W4"] = await PostAsync(token, Security(account, "StockOut", mmm, 30m, "2026-06-25T01:00:00Z"))
        };
        (await LegCostAsync(w["W4"])).ShouldBe(-228m);
        return new ExampleWorld(tenant, token, customer, account, mmm, w);
    }

    private sealed record ExampleWorld(
        Tenant Tenant,
        string Token,
        Guid CustomerId,
        Guid AccountId,
        Guid InstrumentId,
        IReadOnlyDictionary<string, Guid> T)
    {
        public IReadOnlyDictionary<string, Guid> A => T;

        public IReadOnlyDictionary<string, Guid> V => T;

        public IReadOnlyDictionary<string, Guid> W => T;
    }
}
