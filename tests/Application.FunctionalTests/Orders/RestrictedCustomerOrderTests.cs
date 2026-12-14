using System.Net;
using MyWealthV2.Application.FunctionalTests.DueDiligence;

namespace MyWealthV2.Application.FunctionalTests.Orders;

/// <summary>Due-diligence-decision R33, R36: a buy order for a restricted Customer is refused, and placed again once the
/// restriction is lifted.</summary>
[Parallelizable]
public class RestrictedCustomerOrderTests : TestBase
{
    [Test]
    public async Task ABuyOrder_ForARestrictedCustomer_IsRefused_UntilTheLift()
    {
        var world = await OrderWorld.CreateAsync();
        var restriction = await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        await RestrictionHttp.ShouldBeRestrictedAsync(
            await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 1m)),
            "place a buy order");
        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(0);

        await RestrictionHttp.LiftAsync(world.TenantAdmin, world.Customer.PublicId, restriction);
        var placed = await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 1m));
        placed.StatusCode.ShouldBe(HttpStatusCode.Created, await placed.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ADisabledCustomer_IsRefusedAsDisabled_BeforeTheRestriction()
    {
        var world = await OrderWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);
        await BankFeed.BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, disabled: true);

        var response = await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 1m));

        (await Infrastructure.ProblemResponse.ReadAsync(response)).Code.ShouldBe("disabled");
    }
}
