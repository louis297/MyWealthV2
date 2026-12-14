using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Rebalances;

/// <summary>Due-diligence-decision R33, R35, R36: a rebalance of a restricted Customer's account is not proposed, not
/// confirmed and places no further wave; the fills of a wave already placed are booked.</summary>
[Parallelizable]
public class RestrictedCustomerRebalanceTests : TestBase
{
    private const string Message = "The account's customer is restricted.";

    [Test]
    public async Task Propose_ForARestrictedCustomer_IsNotEligible_AndAfterTheLiftIsProposed()
    {
        var world = await RebalanceWorld.CreateAsync();
        var restriction = await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Orders.Customer.PublicId);

        var response = await RebalanceHttp.ProposeAsync(world.Adviser, world.AccountId);

        (await RebalanceHttp.CodeAsync(response)).ShouldBe("account_not_eligible");
        (await RebalanceHttp.DetailAsync(response)).ShouldBe(Message);
        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(0);

        await RestrictionHttp.LiftAsync(world.TenantAdmin, world.Orders.Customer.PublicId, restriction);
        (await world.ProposeAsync()).Status.ShouldBe("Proposed");
    }

    [Test]
    public async Task Confirm_AfterARestriction_IsNotEligible_AndStaysProposed()
    {
        var world = await RebalanceWorld.CreateAsync();
        var (_, id) = await world.ProposeAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Orders.Customer.PublicId);

        var response = await RebalanceHttp.ConfirmAsync(world.Adviser, id);

        (await RebalanceHttp.CodeAsync(response)).ShouldBe("account_not_eligible");
        (await RebalanceHttp.DetailAsync(response)).ShouldBe(Message);
        (await RebalanceHttp.RebalanceAsync(id)).Status.ShouldBe(RebalanceStatus.Proposed);
        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(0);
    }

    [Test]
    public async Task ARestrictionBetweenTwoWaves_BooksTheFillsOfTheFirst_AndEndsTheRebalanceIncomplete()
    {
        var world = await RebalanceWorld.CreateAsync();
        var old = await OrderHttp.CreateInstrumentAsync(world.TenantAdmin, "OLD", "USD", 25m);
        await OrderHttp.InsertHoldingAsync(world.AccountId, old, 40m, price: 25m);
        var (_, id) = await world.ProposeAsync();
        await RebalanceHttp.ConfirmedAsync(world.Adviser, id);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Orders.Customer.PublicId);

        await RebalanceHttp.FillWaveAsync(id);

        var rebalance = await RebalanceHttp.RebalanceAsync(id);
        rebalance.Status.ShouldBe(RebalanceStatus.Incomplete);
        rebalance.FailureCode.ShouldBe("account_not_eligible");
        var orders = await RebalanceHttp.OrdersOfAsync(id);
        orders.ShouldAllBe(order => order.Side == OrderSide.Sell);
        orders.ShouldAllBe(order => order.Status == OrderStatus.Filled);
    }
}
