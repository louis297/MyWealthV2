using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using static MyWealthV2.Application.FunctionalTests.LedgerChecks.LedgerCheckHttp;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Transactions;

/// <summary>
/// Backdated entries R14, R16: the quantity of a <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> is the new total from its
/// <c>bookedAt</c>, and an entry dated before one is refused (example 5).
/// </summary>
[Parallelizable]
public class BackdatedSplitTests : TestBase
{
    private const string BeforeASplitMessage =
        "A split, bonus or scrip booked on 2026-06-10 (UTC) set this holding to a stated quantity. Reverse it, enter this transaction, then enter it again.";

    [TestCase("Split")]
    [TestCase("Bonus")]
    [TestCase("Scrip")]
    public async Task Example5_ASplitEnteredLate_StoresTheChangeAtItsPlace_AndRestatesW3(string type)
    {
        var world = await Example5Async();

        var w4 = await PostAsync(world.Token, Stated(world, type, 200m, "2026-06-10T01:00:00Z"));

        (await LegAsync(w4)).Quantity.ShouldBe(100m);
        (await LegCostAsync(w4)).ShouldBe(0m);
        (await LegCostAsync(world.W["W3"])).ShouldBe(-228m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((220m, 1672m));
        var record = (await RecordsAsync(world.TenantId)).ShouldHaveSingleItem();
        (record.Cause, record.CauseTransactionId, record.RestatedLegs).ShouldBe(("Entry", w4, 1));
    }

    [Test]
    public async Task Example5_ASplitToTheQuantityOfItsPlace_IsRefused()
    {
        var world = await Example5Async();

        var response = await CustodialHttp.PostAsync(world.Token, Stated(world, "Split", 100m, "2026-06-10T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["New quantity must differ from the current quantity."]);
    }

    [TestCase("Split")]
    [TestCase("Bonus")]
    [TestCase("Scrip")]
    public async Task Example5_AnEntryBeforeTheSplit_IsRefusedWithItsDate_AndWritesNothing(string type)
    {
        var world = await Example5Async();
        await PostAsync(world.Token, Stated(world, type, 200m, "2026-06-10T01:00:00Z"));
        var before = await TenantStateAsync(world.TenantId);

        var response = await CustodialHttp.PostAsync(
            world.Token, Security(world.AccountId, "StockIn", world.InstrumentId, 10m, "2026-06-05T01:00:00Z", cost: 100m));

        (await RefusalAsync(response)).ShouldBe([BeforeASplitMessage]);
        (await TenantStateAsync(world.TenantId)).ShouldBe(before);
    }

    [TestCase("Sell")]
    [TestCase("StockOut")]
    [TestCase("Split")]
    public async Task Example5_EveryEntryWithASecurityLegBeforeTheSplit_IsRefused(string type)
    {
        var world = await Example5Async();
        await PostAsync(world.Token, Stated(world, "Split", 200m, "2026-06-10T01:00:00Z"));
        await PostAsync(world.Token, Cash(world.AccountId, "TransferIn", 1000m, "2026-06-01T01:00:00Z"));
        var body = type switch
        {
            "Sell" => Trade(world.AccountId, "Sell", world.InstrumentId, 10m, 10.00m, "2026-06-05T01:00:00Z"),
            "StockOut" => Security(world.AccountId, "StockOut", world.InstrumentId, 10m, "2026-06-05T01:00:00Z"),
            _ => Stated(world, "Split", 300m, "2026-06-05T01:00:00Z")
        };

        (await RefusalAsync(await CustodialHttp.PostAsync(world.Token, body))).ShouldBe([BeforeASplitMessage]);
    }

    [Test]
    public async Task Example5_AStockInOfTheSplitsInstant_IsAccepted()
    {
        var world = await Example5Async();
        await PostAsync(world.Token, Stated(world, "Split", 200m, "2026-06-10T01:00:00Z"));

        await PostAsync(world.Token, Security(world.AccountId, "StockIn", world.InstrumentId, 10m, "2026-06-10T01:00:00Z", cost: 100m));

        (await LegCostAsync(world.W["W3"])).ShouldBe(-230.7692m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((230m, 1769.2308m));
    }

    [Test]
    public async Task ASplitDatedBeforeAnyLegOfTheHolding_IsRefused()
    {
        var world = await Example5Async();

        var response = await CustodialHttp.PostAsync(world.Token, Stated(world, "Split", 50m, "2026-06-01T01:00:00Z"));

        (await RefusalAsync(response)).ShouldBe(["A holding must already exist."]);
    }

    [Test]
    public async Task AfterTheLaterSplitIsReversed_TheEntryBeforeItIsAccepted()
    {
        var world = await Example5Async();
        var w4 = await PostAsync(world.Token, Stated(world, "Split", 200m, "2026-06-10T01:00:00Z"));
        await CreatedAsync(await CustodialHttp.ReverseAsync(world.Token, w4));

        await PostAsync(world.Token, Security(world.AccountId, "StockIn", world.InstrumentId, 10m, "2026-06-05T01:00:00Z", cost: 100m));

        // The walk without W4: 110 / 1,100, then 160 / 2,000; W3 releases 2,000 × 30 ÷ 160.
        (await LegCostAsync(world.W["W3"])).ShouldBe(-375m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBe((130m, 1625m));
    }

    private static Dictionary<string, object?> Stated(SplitWorld world, string type, decimal newTotal, string bookedAt)
    {
        var body = Split(world.AccountId, world.InstrumentId, newTotal, bookedAt);
        body["type"] = type;
        return body;
    }

    /// <summary>Example 5 of §1.1: F4 with W1…W3, in the order of the dates.</summary>
    private static async Task<SplitWorld> Example5Async()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        var f4 = await AccountHttp.OpenAccountAsync(token, customer.PublicId, "F4", "Brokerage", "USD");
        var hhh = await CustodialHttp.CreateInstrumentAsync(token, "HHH", "USD", price: null);
        var w = new Dictionary<string, Guid>
        {
            ["W1"] = await PostAsync(token, Security(f4, "StockIn", hhh, 100m, "2026-06-02T01:00:00Z", cost: 1000m)),
            ["W2"] = await PostAsync(token, Security(f4, "StockIn", hhh, 50m, "2026-06-20T01:00:00Z", cost: 900m)),
            ["W3"] = await PostAsync(token, Security(f4, "StockOut", hhh, 30m, "2026-06-25T01:00:00Z"))
        };
        (await LegCostAsync(w["W3"])).ShouldBe(-380m);
        return new SplitWorld(tenant.Id, token, f4, hhh, w);
    }

    private sealed record SplitWorld(int TenantId, string Token, Guid AccountId, Guid InstrumentId, IReadOnlyDictionary<string, Guid> W);
}
