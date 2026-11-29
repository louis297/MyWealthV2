using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Backdated entries R12, R13, R17–R24: a <c>Sell</c> and a <c>StockOut</c> take their quantity test and their release
/// from the holding at their own place, the walk of the holding has no fault after the entry, and the entry ends with a
/// ledger replay of its holding in its own database transaction (examples 1 to 4, §7).
/// </summary>
[Parallelizable]
public class BackdatedSecurityEntryTests : TestBase
{
    [Test]
    public async Task Example1_APurchaseEnteredLate_RestatesT3AndT4_WithARecord()
    {
        var world = await Example1Async();
        var outbox = await OutboxCountAsync();

        var t5 = await PostAsync(world.Token, Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 16.00m, "2026-03-05T01:00:00Z"));

        (await LegCostAsync(world.T["T3"])).ShouldBe(-520m);
        (await LegCostAsync(world.T["T4"])).ShouldBe(-390m);
        (await LegCostAsync(t5)).ShouldBe(1600m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((130m, 1690m));
        var record = (await RecordsAsync(world.TenantId)).ShouldHaveSingleItem();
        record.ShouldSatisfyAllConditions(
            row => row.Cause.ShouldBe("Entry"),
            row => row.CauseTransactionId.ShouldBe(t5),
            row => row.RanByUserId.ShouldNotBeNull(),
            row => row.Quantity.ShouldBe(130m),
            row => row.CostBefore.ShouldBe(1900m),
            row => row.CostAfter.ShouldBe(1690m),
            row => row.ProjectionQuantityBefore.ShouldBe(30m),
            row => row.ProjectionCostBefore.ShouldBe(300m),
            row => row.RestatedLegs.ShouldBe(2));
        (await LegRowsAsync(world.T["T3"])).ShouldBe([(-400m, -520m)]);
        (await LegRowsAsync(world.T["T4"])).ShouldBe([(-300m, -390m)]);
        (await LegRowsAsync(t5)).ShouldBeEmpty();
        var check = await ReadAsync(world.TenantPublicId);
        check.GetProperty("agrees").GetBoolean().ShouldBeTrue();
        HoldingRows(check).ShouldBeEmpty();
        (await OutboxCountAsync() - outbox).ShouldBe(await OutboxDeltaOfAPlainBuyAsync(world));
    }

    [Test]
    public async Task Example1_TheReplay_ChangesNoCashLegNoQuantityAndNoHeader()
    {
        var world = await Example1Async();
        var before = await FactsAsync([.. world.T.Values]);

        await PostAsync(world.Token, Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 16.00m, "2026-03-05T01:00:00Z"));

        (await FactsAsync([.. world.T.Values])).ShouldBe(before);
    }

    [Test]
    public async Task Example2_ASaleEnteredLate_ReleasesTheAverageOfItsPlace_AndRestatesU4()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f2 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F2", "Brokerage", "USD");
        var fff = await CustodialHttp.CreateInstrumentAsync(token, "FFF", "USD", price: null);
        await PostAsync(token, Cash(f2, "TransferIn", 10_000m, "2026-04-01T01:00:00Z"));
        await PostAsync(token, Trade(f2, "Buy", fff, 100m, 10.00m, "2026-04-02T01:00:00Z"));
        await PostAsync(token, Trade(f2, "Buy", fff, 100m, 20.00m, "2026-04-10T01:00:00Z"));
        var u4 = await PostAsync(token, Trade(f2, "Sell", fff, 100m, 22.00m, "2026-04-20T01:00:00Z"));

        var u5 = await PostAsync(token, Trade(f2, "Sell", fff, 50m, 12.00m, "2026-04-05T01:00:00Z"));

        (await LegCostAsync(u5)).ShouldBe(-500m);
        (await LegCostAsync(u4)).ShouldBe(-1666.6667m);
        (await HoldingAsync(f2, fff)).ShouldBe((50m, 833.3333m));
        (await LegRowsAsync(u5)).ShouldBeEmpty();
        var record = (await RecordsAsync(tenant.Id)).ShouldHaveSingleItem();
        (record.CostBefore, record.CostAfter, record.ProjectionQuantityBefore, record.ProjectionCostBefore, record.RestatedLegs)
            .ShouldBe((1000m, 833.3333m, 100m, 1500m, 1));
    }

    [Test]
    public async Task Example3_AStockOutBeforeTheSharesArrived_IsRefused_AndWritesNothing()
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(
            world.Token, Security(world.AccountId, "StockOut", world.InstrumentId, 60m, "2026-04-30T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["Quantity cannot exceed the quantity held on 2026-04-30 (UTC)."]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task Example3_ASaleThatALaterSaleNeeds_IsRefused_AndWritesNothing()
    {
        var world = await Example3Async();
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(
            world.Token, Trade(world.AccountId, "Sell", world.InstrumentId, 50m, 12.00m, "2026-05-05T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["This entry would leave the holding below zero on 2026-05-10 (UTC)."]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [Test]
    public async Task Example4_AnEntryAfterAFault_IsRefused_AndAStockInBeforeIt_RepairsTheHolding()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e3 = await LedgerCheckHttp.Example3Async(token, customer.PublicId);
        var later = Security(e3.AccountId, "StockIn", e3.InstrumentId, 10m, "2026-07-01T01:00:00Z", cost: 100m);
        var before = await TenantStateAsync(tenant.Id);

        (await RefusalAsync(await CustodialHttp.PostAsync(token, later))).ShouldBe([
            "The history of this holding cannot be walked from 2026-06-01 (UTC). Enter the missing earlier transaction, or reverse the one booked then."
        ]);
        (await TenantStateAsync(tenant.Id)).ShouldBe(before);

        await PostAsync(token, Security(e3.AccountId, "StockIn", e3.InstrumentId, 20m, "2026-05-31T01:00:00Z", cost: 300m));

        (await LegCostAsync(e3.C2)).ShouldBe(-300m);
        (await HoldingAsync(e3.AccountId, e3.InstrumentId)).ShouldBe((50m, 500m));
        var record = (await RecordsAsync(tenant.Id)).ShouldHaveSingleItem();
        (record.CostBefore, record.CostAfter, record.ProjectionQuantityBefore, record.ProjectionCostBefore)
            .ShouldBe((600m, 500m, 30m, 300m));
        HoldingRows(await ReadAsync(tenant.PublicId)).ShouldBeEmpty();

        await PostAsync(token, later);
        (await HoldingAsync(e3.AccountId, e3.InstrumentId)).ShouldBe((60m, 600m));
    }

    [Test]
    public async Task AnEntryThatIsNotBackdated_WritesNoRecord_AndLeavesTheOtherLegs()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "In order", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 5000m, "2026-03-01T01:00:00Z"));
        var buy = await PostAsync(token, Trade(account, "Buy", aaa, 100m, 10.00m, "2026-03-02T01:00:00Z"));
        var leg = Stamp(await LegAsync(buy));

        var sell = await PostAsync(token, Trade(account, "Sell", aaa, 40m, 15.00m, "2026-03-10T01:00:00Z"));

        (await LegCostAsync(sell)).ShouldBe(-400m);
        Stamp(await LegAsync(buy)).ShouldBe(leg);
        (await HoldingAsync(account, aaa)).ShouldBe((60m, 600m));
        (await ReplayCountAsync(tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AHoldingThatDifferedBefore_IsRebuiltByAPlainStockIn()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var e2 = await Example2Async(token, customer.PublicId);

        var stockIn = await PostAsync(token, Security(e2.AccountId, "StockIn", e2.InstrumentId, 10m, "2026-04-01T01:00:00Z", cost: 100m));

        (await LegCostAsync(e2.B["B2"])).ShouldBe(-520m);
        (await LegCostAsync(e2.B["B7"])).ShouldBe(-585m);
        (await HoldingAsync(e2.AccountId, e2.InstrumentId)).ShouldBe((240m, 1595m));
        var record = (await RecordsAsync(tenant.Id)).ShouldHaveSingleItem();
        (record.Cause, record.CauseTransactionId, record.RestatedLegs).ShouldBe(("Entry", stockIn, 2));
        HoldingRows(await ReadAsync(tenant.PublicId)).ShouldBeEmpty();
    }

    [Test]
    public async Task Section7_ASaleWhoseLegsSumBelow0_IsAccepted_AndTheRowIs10At10()
    {
        var (_, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var account = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "Section 7", "Brokerage", "USD");
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "USD", price: null);
        await PostAsync(token, Cash(account, "TransferIn", 5000m, "2026-06-30T01:00:00Z"));
        await PostAsync(token, Trade(account, "Buy", aaa, 100m, 10.00m, "2026-07-01T01:00:00Z"));
        await PostAsync(token, Trade(account, "Buy", aaa, 110m, 1.00m, "2026-07-03T01:00:00Z"));
        var third = await PostAsync(token, Trade(account, "Sell", aaa, 100m, 5.00m, "2026-07-04T01:00:00Z"));
        (await LegCostAsync(third)).ShouldBe(-528.5714m);

        var entry = await PostAsync(token, Trade(account, "Sell", aaa, 100m, 12.00m, "2026-07-02T01:00:00Z"));

        (await LegCostAsync(entry)).ShouldBe(-1000m);
        (await LegCostAsync(third)).ShouldBe(-100m);
        (await HoldingAsync(account, aaa)).ShouldBe((10m, 10m));
    }

    [Test]
    public async Task AReplayOfTheIdempotencyKey_ReturnsTheId_AndAddsNoRecord()
    {
        var world = await Example1Async();
        var key = Guid.NewGuid();
        var body = Trade(world.AccountId, "Buy", world.InstrumentId, 100m, 16.00m, "2026-03-05T01:00:00Z");
        var first = await CreatedAsync(await CustodialHttp.PostAsync(world.Token, body, idempotencyKey: key));

        var again = await CreatedAsync(await CustodialHttp.PostAsync(world.Token, body, idempotencyKey: key));

        again.ShouldBe(first);
        (await ReplayCountAsync(world.TenantId)).ShouldBe(1);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((130m, 1690m));
    }

    private static (decimal Cost, DateTimeOffset LastModified, string RowVersion) Stamp(
        (decimal Quantity, decimal Cost, DateTimeOffset LastModified, string? LastModifiedBy, byte[] RowVersion) leg) =>
        (leg.Cost, leg.LastModified, Convert.ToBase64String(leg.RowVersion));

    /// <summary>Example 1 of §1.1: F1 with T1…T4 in the order of the dates.</summary>
    private static async Task<SecurityWorld> Example1Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f1 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F1", "Brokerage", "USD");
        var eee = await CustodialHttp.CreateInstrumentAsync(token, "EEE", "USD", price: null);
        var t = new Dictionary<string, Guid>
        {
            ["T1"] = await PostAsync(token, Cash(f1, "TransferIn", 5000m, "2026-03-01T01:00:00Z")),
            ["T2"] = await PostAsync(token, Trade(f1, "Buy", eee, 100m, 10.00m, "2026-03-02T01:00:00Z")),
            ["T3"] = await PostAsync(token, Trade(f1, "Sell", eee, 40m, 15.00m, "2026-03-10T01:00:00Z")),
            ["T4"] = await PostAsync(token, Trade(f1, "Sell", eee, 30m, 14.00m, "2026-03-27T01:00:00Z"))
        };
        (await HoldingAsync(f1, eee)).ShouldBe((30m, 300m));
        return new SecurityWorld(tenant.Id, tenant.PublicId, token, customer.PublicId, f1, eee, t);
    }

    /// <summary>Example 3 of §1.1: F3 with V1…V5, in the order of the dates.</summary>
    private static async Task<SecurityWorld> Example3Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f3 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F3", "Brokerage", "USD");
        var ggg = await CustodialHttp.CreateInstrumentAsync(token, "GGG", "USD", price: null);
        await PostAsync(token, Cash(f3, "TransferIn", 3000m, "2026-05-01T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Buy", ggg, 100m, 10.00m, "2026-05-02T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Sell", ggg, 100m, 12.00m, "2026-05-10T01:00:00Z"));
        await PostAsync(token, Trade(f3, "Buy", ggg, 100m, 11.00m, "2026-05-20T01:00:00Z"));
        await PostAsync(token, Cash(f3, "TransferIn", 4000m, "2026-05-25T01:00:00Z"));
        return new SecurityWorld(tenant.Id, tenant.PublicId, token, customer.PublicId, f3, ggg, new Dictionary<string, Guid>());
    }

    /// <summary>The outbox rows a Buy that is not backdated adds, on another Account of the same Customer.</summary>
    private static async Task<int> OutboxDeltaOfAPlainBuyAsync(SecurityWorld world)
    {
        var account = await AccountHttp.OpenAccountAsync(world.Token, world.CustomerId, "Plain", "Brokerage", "USD");
        var instrument = await CustodialHttp.CreateInstrumentAsync(world.Token, "PLN", "USD", price: null);
        await PostAsync(world.Token, Cash(account, "TransferIn", 5000m, "2026-03-01T01:00:00Z"));
        var before = await OutboxCountAsync();
        await PostAsync(world.Token, Trade(account, "Buy", instrument, 100m, 16.00m, "2026-03-05T01:00:00Z"));
        return await OutboxCountAsync() - before;
    }

    private sealed record SecurityWorld(
        int TenantId,
        Guid TenantPublicId,
        string Token,
        Guid CustomerId,
        Guid AccountId,
        Guid InstrumentId,
        IReadOnlyDictionary<string, Guid> T);
}
