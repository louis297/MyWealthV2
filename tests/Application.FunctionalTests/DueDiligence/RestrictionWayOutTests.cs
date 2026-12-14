using System.Net;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.AdjustmentRequests;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-decision R34, R35: a restriction never stops the way out, and cancels nothing under way. Each
/// flow works for a restricted Customer as for another.</summary>
[Parallelizable]
public class RestrictionWayOutTests : TestBase
{
    [Test]
    public async Task AWithdrawal_IsRequestedApprovedAndPaid()
    {
        var world = await OrderWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        var payout = await CustodialHttp.WithdrawAsync(world.AccountId, 100m);

        payout.StatusCode.ShouldBe(HttpStatusCode.Created, await payout.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task ANominatedBankAccount_IsAdded()
    {
        var world = await NominatedWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await NominatedBankAccountHttp.AddAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
    }

    [Test]
    public async Task ASellOrder_IsPlaced()
    {
        var world = await OrderWorld.CreateAsync();
        await OrderHttp.InsertHoldingAsync(world.AccountId, world.InstrumentId, 10m);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        var sell = await OrderHttp.PostAsync(world.Adviser, OrderHttp.Body(world.AccountId, world.InstrumentId, "Sell", 5m));

        sell.StatusCode.ShouldBe(HttpStatusCode.Created, await sell.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AnAccountClosure_IsRequested()
    {
        var world = await OrderWorld.CreateAsync(funding: 0m);
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        await AccountClosureHttp.RequestAsync(world.Adviser, world.AccountId);
    }

    [Test]
    public async Task ATransferOfCash_AndAConversion_BetweenTheCustomersCustodialAccounts_AreBooked()
    {
        var world = await FxWorld.CreateAsync();
        await world.FundNzdAsync(1000m);
        var token = world.Legs.TenantAdmin.AccessToken;
        var savings = await world.OpenAccountAsync(world.Legs.Ned.PublicId, "Ned savings");
        await RestrictionHttp.RestrictAsync(token, world.Legs.Ned.PublicId);

        var transfer = await CustodialHttp.PostAsync(token, new Dictionary<string, object?>
        {
            ["fromAccountId"] = world.NzdAccountId,
            ["toAccountId"] = savings,
            ["amount"] = 100m,
            ["memo"] = null,
            ["reference"] = null
        }, "/transactions/transfer");
        transfer.StatusCode.ShouldBe(HttpStatusCode.Created, await transfer.Content.ReadAsStringAsync());

        var conversion = await CustodialHttp.PostAsync(
            token, FxConversionTests.SellBody(world.NzdAccountId, world.UsdAccountId, 100m), FxConversionTests.FxPath);
        conversion.StatusCode.ShouldBe(HttpStatusCode.Created, await conversion.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AnAdjustmentRequest_IsRequestedAndApproved()
    {
        var world = await AdjustmentRequestWorld.CreateAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        var id = await AdjustmentRequestHttp.RequestAsync(world.TenantAdmin, world.Body(amount: 5m));
        var approve = await AdjustmentRequestHttp.ActAsync(world.SecondTenantAdmin, id, "approve");

        approve.StatusCode.ShouldBe(HttpStatusCode.NoContent, await approve.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AFillOfABuyOrderPlacedBeforeTheRestriction_IsBooked()
    {
        var world = await OrderWorld.CreateAsync();
        var id = await OrderHttp.PlaceAsync(world.Adviser, world.AccountId, world.InstrumentId, "Buy", 2m);
        await BrokerHttp.SendAsync();
        await RestrictionHttp.RestrictAsync(world.TenantAdmin, world.Customer.PublicId);

        var order = await OrderHttp.OrderAsync(id);
        BrokerHttp.Feed.AddFill(order.PublicId, order.Quantity, order.ReferencePrice, "CN-RESTRICTED");
        await BrokerHttp.RunReportsAsync();
        await BrokerHttp.PostFillsAsync();

        (await OrderHttp.OrderAsync(id)).Status.ShouldBe(OrderStatus.Filled);
        (await OrderHttp.GetAsync(world.Adviser, id)).GetProperty("status").GetString().ShouldBe("Filled");
    }
}
