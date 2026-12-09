using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Rebalances;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R3, R6, R7, R10, R11, R13: the handler of <c>OrderFillPosted</c>. Which fill gets a confirmation,
/// once, for whom; and the fill is posted in every case.
/// </summary>
[Parallelizable]
public class QueueTradeConfirmationTests : TestBase
{
    private static InMemoryBrokerFeed Feed => BrokerHttp.Feed;

    private static RecordingReportScheduler Scheduler =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    /// <summary>North with the report granted and, when asked, turned on for Ned.</summary>
    private static async Task<OrderWorld> NorthAsync(bool granted = true, bool turnedOn = true, string name = "North Advisory",
        string code = "north-advisory")
    {
        var world = await OrderWorld.CreateAsync(name, code);
        if (granted)
        {
            await GrantAsync(world.Tenant.PublicId);
            if (turnedOn)
            {
                await TurnAsync(world.TenantAdmin, world.Customer.PublicId, enabled: true);
            }
        }

        return world;
    }

    [Test]
    public async Task APostedFill_OfACustomerTheReportIsOnFor_MakesOneExecution_WithTheSnapshotTheKeyAndEvent()
    {
        var world = await NorthAsync();
        var (orderId, _) = await BrokenTradeTests.FilledAsync(world, 4m);

        await DeliverEventsAsync();

        var fill = await FillAsync(orderId);
        fill.Status.ShouldBe(OrderFillStatus.Posted);
        var execution = (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
        (execution.TriggerKind, execution.Status, execution.EventKey, execution.TriggeredByUserId, execution.CreatedBy)
            .ShouldBe(("Event", "Queued", $"{fill.PublicId:D}:Confirmation", (int?)null, "system"));
        SnapshotOf(execution).ShouldBe((world.Customer.PublicId, orderId, fill.PublicId, "Confirmation"));
        Scheduler.Enqueued.ShouldBe([execution.PublicId]);
    }

    [Test]
    public async Task AnOrderFilledInThreeParts_HasThreeConfirmations()
    {
        var world = await NorthAsync();
        var orderId = await world.PlaceAsync("Buy", 10m);
        await BrokerHttp.SendAsync();
        foreach (var quantity in new[] { 2m, 3m, 5m })
        {
            Feed.AddFill(orderId, quantity, 100.12m, $"CN-{quantity}");
        }

        await BrokerHttp.RunReportsAsync();
        await DeliverEventsAsync();

        var fills = (await OrderHttp.OrderAsync(orderId)).Fills.Select(fill => $"{fill.PublicId:D}:Confirmation").ToList();
        fills.Count.ShouldBe(3);
        (await ExecutionsAsync(world.Tenant.Id)).Select(row => row.EventKey).ShouldBe(fills, ignoreOrder: true);
    }

    [Test]
    public async Task TurnedOff_NotGranted_NotActive_OrWithoutEvent_MakesNone_AndTheFillIsPosted()
    {
        var off = await NorthAsync(turnedOn: false);
        var (offOrder, _) = await BrokenTradeTests.FilledAsync(off, 4m);
        await DeliverEventsAsync();
        (await ExecutionsAsync(off.Tenant.Id)).ShouldBeEmpty();
        (await FillAsync(offOrder)).Status.ShouldBe(OrderFillStatus.Posted);

        var ungranted = await NorthAsync(granted: false, name: "South Advisory", code: "south-advisory");
        var (ungrantedOrder, _) = await BrokenTradeTests.FilledAsync(ungranted, 4m);
        await DeliverEventsAsync();
        (await ExecutionsAsync(ungranted.Tenant.Id)).ShouldBeEmpty();
        (await FillAsync(ungrantedOrder)).Status.ShouldBe(OrderFillStatus.Posted);
    }

    [TestCase(false, """["event"]""")]
    [TestCase(true, """["manual"]""")]
    public async Task AReportNotActive_OrWithoutTheTriggerEvent_MakesNone(bool active, string triggers)
    {
        var world = await NorthAsync();
        await Batches.BatchHttp.SetCatalogAsync(ReportId, active, triggers);
        var (orderId, _) = await BrokenTradeTests.FilledAsync(world, 4m);

        await DeliverEventsAsync();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
        (await FillAsync(orderId)).Status.ShouldBe(OrderFillStatus.Posted);
    }

    // R7: an event delivered twice makes one document.
    [Test]
    public async Task ASecondDelivery_MakesNoSecondExecution()
    {
        var world = await NorthAsync();
        await BrokenTradeTests.FilledAsync(world, 4m);
        await DeliverEventsAsync();

        await RedeliverAsync<OrderFillPosted>();

        (await ExecutionsAsync(world.Tenant.Id)).ShouldHaveSingleItem();
    }

    // R10: a fill that is already Broken when its event is handled gets no confirmation.
    [Test]
    public async Task AFillAlreadyBrokenWhenTheEventIsHandled_GetsNone()
    {
        var world = await NorthAsync();
        var (orderId, fillReport) = await BrokenTradeTests.FilledAsync(world, 4m);
        Feed.AddBroken(orderId, fillReport);
        await BrokerHttp.RunReportsAsync();
        (await FillAsync(orderId)).Status.ShouldBe(OrderFillStatus.Broken);

        await DeliverEventsAsync();

        (await ExecutionsAsync(world.Tenant.Id)).Where(row => row.EventKey!.EndsWith(":Confirmation")).ShouldBeEmpty();
    }

    // R10: a fill of a rebalance order counts like any.
    [Test]
    public async Task AFillOfARebalanceOrder_IsConfirmed()
    {
        var world = await RebalanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        await TurnAsync(world.TenantAdmin, world.Orders.Customer.PublicId, enabled: true);
        var (_, rebalanceId) = await world.ProposeAsync();
        await RebalanceHttp.ConfirmedAsync(world.Adviser, rebalanceId);
        var filled = await RebalanceHttp.FillWaveAsync(rebalanceId);
        filled.ShouldNotBeEmpty();

        await DeliverEventsAsync();

        var keys = (await RebalanceHttp.OrdersOfAsync(rebalanceId))
            .SelectMany(order => order.Fills).Where(fill => fill.Status == OrderFillStatus.Posted)
            .Select(fill => $"{fill.PublicId:D}:Confirmation").ToList();
        keys.ShouldNotBeEmpty();
        (await ExecutionsAsync(world.Tenant.Id)).Select(row => row.EventKey).ShouldBe(keys, ignoreOrder: true);
    }

    // R11: a trade typed on an External account raises no event and has no confirmation.
    [Test]
    public async Task AHandTradeOnAnExternalAccount_RaisesNoEvent_AndHasNone()
    {
        var world = await NorthAsync();
        var external = await CustodialHttp.OpenExternalAsync(world.TenantAdmin, world.Customer.PublicId);
        (await CustodialHttp.FundAsync(world.TenantAdmin, external, 250m, external: true)).StatusCode.ShouldBe(HttpStatusCode.Created);

        await ValuationHttp.PostAsync(world.TenantAdmin, ValuationHttp.Trade(
            external, "Buy", world.InstrumentId, 1m, 100m, DateTimeOffset.UtcNow.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ")));
        await DeliverEventsAsync();

        (await OutboxRowsAsync<OrderFillPosted>()).ShouldBeEmpty();
        (await ExecutionsAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    // Two tenants: the event of one Tenant stores no execution in the other.
    [Test]
    public async Task TheEventOfOneTenant_StoresNoExecutionInTheOther()
    {
        var north = await NorthAsync();
        var south = await NorthAsync(name: "South Advisory", code: "south-advisory");
        var (orderId, _) = await BrokenTradeTests.FilledAsync(north, 4m);

        await DeliverEventsAsync();

        var execution = (await ExecutionsAsync(north.Tenant.Id)).ShouldHaveSingleItem();
        SnapshotOf(execution).CustomerId.ShouldBe(north.Customer.PublicId);
        SnapshotOf(execution).OrderId.ShouldBe(orderId);
        (await ExecutionsAsync(south.Tenant.Id)).ShouldBeEmpty();
    }

    private static async Task<List<OutboxMessage>> OutboxRowsAsync<TEvent>()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var type = typeof(TEvent).FullName!;
        return await db.OutboxMessages.AsNoTracking().Where(row => row.Type == type).ToListAsync();
    }
}
