using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Broker;
using MyWealthV2.Application.FunctionalTests.TradeSettlements;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Events;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Data.Entities;

namespace MyWealthV2.Application.FunctionalTests.Orders;

/// <summary>
/// Trade-confirmation R3, R4: posting a fill and breaking a posted one store an event in the outbox, with its Tenant in
/// the column, in the database transaction that changed the fill. The fill is posted as before.
/// </summary>
[Parallelizable]
public class OrderFillEventsOutboxTests : TestBase
{
    private static InMemoryBrokerFeed Feed => BrokerHttp.Feed;

    [Test]
    public async Task PostingAFill_StoresOrderFillPosted_WithItsFourValues()
    {
        var world = await OrderWorld.CreateAsync();

        var (id, _) = await BrokenTradeTests.FilledAsync(world, 4m);

        var order = await OrderHttp.OrderAsync(id);
        var fill = order.Fills.Single();
        fill.Status.ShouldBe(OrderFillStatus.Posted);
        var row = (await RowsAsync<OrderFillPosted>()).ShouldHaveSingleItem();
        var raised = (OrderFillPosted)OutboxSerializer.Deserialize(row.Type, row.Payload);
        (raised.TenantId, raised.OrderId, raised.FillId, raised.OccurredAt).ShouldBe((order.TenantId, id, fill.PublicId, fill.PostedAt!.Value));
        (row.TenantId, row.OccurredAt, row.Status).ShouldBe(((int?)order.TenantId, fill.PostedAt!.Value, "Pending"));
    }

    [Test]
    public async Task BreakingAPostedFill_StoresOrderFillBroken_WithItsFourValues()
    {
        var world = await OrderWorld.CreateAsync();
        var (id, fillReport) = await BrokenTradeTests.FilledAsync(world, 4m);
        Feed.AddBroken(id, fillReport);

        await BrokerHttp.RunReportsAsync();

        var order = await OrderHttp.OrderAsync(id);
        var fill = order.Fills.Single();
        fill.BreakOutcome.ShouldBe(FillBreakOutcome.Reversed);
        var row = (await RowsAsync<OrderFillBroken>()).ShouldHaveSingleItem();
        var raised = (OrderFillBroken)OutboxSerializer.Deserialize(row.Type, row.Payload);
        (raised.TenantId, raised.OrderId, raised.FillId, raised.OccurredAt).ShouldBe((order.TenantId, id, fill.PublicId, fill.BrokenAt!.Value));
        row.TenantId.ShouldBe(order.TenantId);
    }

    [Test]
    public async Task BreakingAPendingFill_StoresNoEvent()
    {
        var world = await OrderWorld.CreateAsync(funding: 1055.25m);
        var id = await world.PlaceAsync("Buy", 10m);
        await BrokerHttp.SendAsync();
        // Above the price limit, with no cash for it: the fill is held Pending.
        var fillReport = Feed.AddFill(id, 10m, 110m);
        await BrokerHttp.RunReportsAsync();
        (await OrderHttp.OrderAsync(id)).Fills.Single().Status.ShouldBe(OrderFillStatus.Pending);
        Feed.AddBroken(id, fillReport.Id!);

        await BrokerHttp.RunReportsAsync();

        (await OrderHttp.OrderAsync(id)).Fills.Single().BreakOutcome.ShouldBe(FillBreakOutcome.NotPosted);
        (await RowsAsync<OrderFillPosted>()).ShouldBeEmpty();
        (await RowsAsync<OrderFillBroken>()).ShouldBeEmpty();
    }

    private static async Task<List<OutboxMessage>> RowsAsync<TEvent>()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var type = typeof(TEvent).FullName!;
        return await db.OutboxMessages.AsNoTracking().Where(row => row.Type == type).ToListAsync();
    }
}
