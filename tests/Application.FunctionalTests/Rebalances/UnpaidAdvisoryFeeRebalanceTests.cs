using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.CollectionWorld;

namespace MyWealthV2.Application.FunctionalTests.Rebalances;

/// <summary>Advisory-fee-collection R20 (§1.1 F): the plan of a rebalance starts from available cash, so an unpaid
/// advisory fee on an assigned account is taken off the value the plan invests and the plan buys nothing.</summary>
[Parallelizable]
public class UnpaidAdvisoryFeeRebalanceTests : TestBase
{
    [Test]
    public async Task ThePlan_StartsFromAvailableCashLessTheUnpaidFee_AndBuysNothing()
    {
        // 96 ACME at 100.00 and 128 BETA at 50.00, the portfolio's 60 % and 40 % of 16,000.00, bought by hand at 25.00
        // with all of the account's cash.
        var world = await RebalanceWorld.CreateAsync(funding: 5_600m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.AcmeId, 96m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.BetaId, 128m);
        await InsertScheduleAsync(world.Tenant.Id, "USD", On(4, 1), S1);
        await ValuationRunDb.SetCreatedAsync(world.AccountId, On(3, 25));
        await ValueAsync(world.AccountId, On(4, 1), On(4, 30), 16_000m);
        await AccrueAsync(world.AccountId, On(4, 30));
        (await ChargesAsync(world.AccountId)).Single().Unpaid.ShouldBe(13.15m);

        var (status, id) = await world.ProposeAsync();

        status.ShouldBe("Proposed");
        var item = await RebalanceHttp.GetAsync(world.Adviser, id);
        item.GetProperty("cash").GetDecimal().ShouldBe(-13.15m);
        item.GetProperty("totalValue").GetDecimal().ShouldBe(15_986.85m);
        item.GetProperty("lines").EnumerateArray().Select(line => line.GetProperty("side").GetString())
            .ShouldNotContain("Buy");
    }
}
