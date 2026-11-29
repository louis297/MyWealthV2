using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Custody;
using static MyWealthV2.Application.FunctionalTests.LedgerReplays.LedgerReplayHttp;
using static MyWealthV2.Application.FunctionalTests.Transactions.BackdatedHttp;

namespace MyWealthV2.Application.FunctionalTests.Custody;

/// <summary>
/// Reverse-in-any-order R3, R4, R18–R20: on a Custodial account a hand <c>Buy</c> with source <c>Manual</c> is reversed
/// whatever was posted after it, and the ledger replay restates the later fill. Who may reverse is unchanged.
/// </summary>
[Parallelizable]
public class CustodialReverseInAnyOrderTests : TestBase
{
    [Test]
    public async Task AManualBuy_WithALaterSellFill_IsReversed_AndTheFillsLegIsRestated_WithARecordOfTheCaller()
    {
        var (world, first, sale) = await WorldAsync();

        var reversal = await CreatedAsync(await CustodialHttp.ReverseAsync(world.TenantAdmin, first));

        (await LegCostAsync(sale)).ShouldBe(-500m);
        (await HoldingAsync(world.AccountId, world.InstrumentId)).ShouldBeNull();
        var record = (await RecordsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        record.ShouldSatisfyAllConditions(
            row => row.Cause.ShouldBe("Reversal"),
            row => row.CauseTransactionId.ShouldBe(reversal),
            row => row.RanByUserId.ShouldNotBeNull(),
            row => row.CostBefore.ShouldBe(125m),
            row => row.CostAfter.ShouldBe(0m),
            row => row.RestatedLegs.ShouldBe(1));
    }

    [Test]
    public async Task TheFill_IsStillNotReversedByHand()
    {
        var (world, _, sale) = await WorldAsync();

        var response = await CustodialHttp.ReverseAsync(world.TenantAdmin, sale);

        (await RefusalAsync(response)).ShouldBe([CustodyRules.HandReverseMessage]);
    }

    /// <summary>Two Buys typed before orders (10 at 25.00, then 10 at 50.00), then a sell order of 10 filled at
    /// 100.00, which releases half of 750.</summary>
    private static async Task<(OrderWorld World, Guid First, Guid Sale)> WorldAsync()
    {
        var world = await OrderWorld.CreateAsync(feeSchedule: false);
        var first = await CustodialHttp.InsertManualTradeAsync(world.AccountId, "Buy", world.InstrumentId, 10m, price: 25m);
        await CustodialHttp.InsertManualTradeAsync(world.AccountId, "Buy", world.InstrumentId, 10m, price: 50m);
        var sell = await world.PlaceAsync("Sell", 10m);
        await BrokerHttp.SendAsync();
        BrokerHttp.Feed.AddFill(sell, 10m, 100m);
        await BrokerHttp.RunReportsAsync();
        var fill = (await OrderHttp.OrderAsync(sell)).Fills.Single();
        var sale = await TransactionPublicIdAsync(fill.TransactionId!.Value);
        (await LegCostAsync(sale)).ShouldBe(-375m);
        return (world, first, sale);
    }

    private static async Task<Guid> TransactionPublicIdAsync(int id)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MyWealthV2.Infrastructure.Data.ApplicationDbContext>();
        return await db.Transactions.IgnoreQueryFilters().Where(row => row.Id == id).Select(row => row.PublicId).SingleAsync();
    }
}
