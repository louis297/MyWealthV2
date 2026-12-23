using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R9: being due for advice review stops nothing. Each flow works for a Customer who is due as for
/// another, and the advice reads as it did.</summary>
[Parallelizable]
public class AdviceReviewStopsNothingTests : TestBase
{
    private static async Task DueAsync(string token, Guid customer) =>
        (await ReviewAsync(token, customer)).GetProperty("due").GetBoolean().ShouldBeTrue();

    [Test]
    public async Task APortfolio_IsAssigned_WithTheGateOffAndOn_AndTheAdviceReadsInForce()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var portfolio = await AdviceHttp.PortfolioAsync(token, "Growth 80/20");

        foreach (var needsAdvice in new[] { false, true })
        {
            await AssignmentAdviceHttp.SetAsync(world.Tenant, needsAdvice);
            var (record, recommendation) = await AssignmentAdviceHttp.GivenAsync(token, customer, "Assign", null, portfolio, "Accepted");
            await RaiseAsync(token, customer);
            await DueAsync(token, customer);
            var account = await AdviceHttp.AccountAsync(world, name: $"Gate {needsAdvice}");

            await AssignmentAdviceHttp.AssignAsync(token, account, portfolio, recommendation).ShouldBeAsync(HttpStatusCode.OK);

            (await AssignmentAdviceHttp.StatusAsync(token, account)).ShouldBe("Follows");
            var item = await AdviceHttp.GetAsync(token, customer, record);
            AdviceHttp.TextOf(item, "status").ShouldBe("Given");
            item.GetProperty("replacedBy").ValueKind.ShouldBe(JsonValueKind.Null);
            item.GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
            await DueAsync(token, customer);
        }
    }

    [Test]
    public async Task AnAdviceRecord_IsGiven()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        await RaiseAsync(token, customer);
        await DueAsync(token, customer);

        var given = await AdviceHttp.GiveAsync(token, customer, await AdviceHttp.OpenAsync(token, customer, AdviceHttp.Body()));

        AdviceHttp.TextOf(given, "status").ShouldBe("Given");
    }

    [Test]
    public async Task ARebalance_IsConfirmed()
    {
        var world = await RebalanceWorld.CreateAsync();
        await RaiseAsync(world.Adviser, world.Orders.Customer.PublicId);
        var proposed = await world.ProposeAsync();

        await RebalanceHttp.ConfirmedAsync(world.Adviser, proposed.RebalanceId);

        await DueAsync(world.Adviser, world.Orders.Customer.PublicId);
    }

    [Test]
    public async Task ABuyOrder_IsPlaced()
    {
        var world = await OrderWorld.CreateAsync();
        await RaiseAsync(world.Adviser, world.Customer.PublicId);

        var buy = await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Buy", 5m));

        buy.StatusCode.ShouldBe(HttpStatusCode.Created, await buy.Content.ReadAsStringAsync());
        await DueAsync(world.Adviser, world.Customer.PublicId);
    }
}
