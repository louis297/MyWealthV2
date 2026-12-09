using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R26: <c>triggerKind</c> on <c>GET /reports/executions</c>. Without it an execution made by an event is
/// left off, so the History of both portals is the one of today.
/// </summary>
[Parallelizable]
public class ExecutionTriggerKindTests : TestBase
{
    private sealed record Stored(OrderWorld World, Guid Manual, Guid Scheduled, Guid Event);

    /// <summary>North with one execution of each trigger kind for Ned, stored in that order.</summary>
    private static async Task<Stored> StoredAsync()
    {
        var world = await OrderWorld.CreateAsync();
        var manual = await StoreAsync(world.Tenant.Id, world.Customer.PublicId, "Manual");
        var scheduled = await StoreAsync(world.Tenant.Id, world.Customer.PublicId, "Scheduled");
        var happened = await StoreAsync(world.Tenant.Id, world.Customer.PublicId, "Event");
        return new Stored(world, manual, scheduled, happened);
    }

    private static async Task<(List<Guid> Ids, int Total)> ListAsync(string token, string query = "")
    {
        var page = await BatchHttp.ReadAsync(token, $"/reports/executions{query}");
        return (page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList(),
            page.GetProperty("totalCount").GetInt32());
    }

    [Test]
    public async Task WithoutTheFilter_AnExecutionOfAnEvent_IsLeftOff_ForEveryReader()
    {
        var stored = await StoredAsync();

        foreach (var token in new[] { stored.World.TenantAdmin, stored.World.Adviser, stored.World.CustomerToken })
        {
            var (ids, total) = await ListAsync(token);
            ids.ShouldBe([stored.Scheduled, stored.Manual], ignoreOrder: true);
            total.ShouldBe(2);
        }

        (await ListAsync(stored.World.TenantAdmin, $"?customerId={stored.World.Customer.PublicId}")).Ids
            .ShouldBe([stored.Scheduled, stored.Manual], ignoreOrder: true);
    }

    [Test]
    public async Task EachValue_AndAPair_KeepThoseTriggerKinds_AndTheTotalCountsThem()
    {
        var stored = await StoredAsync();
        var admin = stored.World.TenantAdmin;

        await ShouldListAsync(admin, "?triggerKind=Event", stored.Event);
        await ShouldListAsync(admin, "?triggerKind=Manual", stored.Manual);
        await ShouldListAsync(admin, "?triggerKind=Scheduled", stored.Scheduled);
        var (pair, total) = await ListAsync(admin, "?triggerKind=Manual,Event");
        pair.ShouldBe([stored.Event, stored.Manual], ignoreOrder: true);
        total.ShouldBe(2);
        await ShouldListAsync(admin, "?triggerKind=Event&page=1&pageSize=1", stored.Event);
    }

    private static async Task ShouldListAsync(string token, string query, Guid only)
    {
        var (ids, total) = await ListAsync(token, query);
        ids.ShouldBe([only]);
        total.ShouldBe(1);
    }

    // R26: inside what the caller can see.
    [Test]
    public async Task TheFilter_KeepsInsideWhatTheCallerCanSee()
    {
        var stored = await StoredAsync();

        (await ListAsync(stored.World.CustomerToken, "?triggerKind=Event")).Ids.ShouldBe([stored.Event]);
        (await ListAsync(stored.World.OtherCustomerToken, "?triggerKind=Event")).Ids.ShouldBeEmpty();
        (await ListAsync(await stored.World.OtherAdviserAsync(), "?triggerKind=Event")).Ids.ShouldBeEmpty();
    }

    [TestCase("Events")]
    [TestCase("event")]
    [TestCase("Manual,")]
    [TestCase("Manual,Nope")]
    public async Task AValueThatIsNoTriggerKind_Is400AtTriggerKind(string value)
    {
        var stored = await StoredAsync();

        var response = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions?triggerKind={value}", stored.World.TenantAdmin);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CorporateActionHttp.ErrorsAsync(response)).Keys.ShouldBe(["TriggerKind"]);
    }

    // R26: one execution and its download do not look at the trigger kind.
    [Test]
    public async Task OneExecutionOfAnEvent_IsReadAsAnyOther()
    {
        var stored = await StoredAsync();

        var item = await BatchHttp.ReadAsync(stored.World.CustomerToken, $"/reports/executions/{stored.Event}");

        (item.GetProperty("id").GetGuid(), item.GetProperty("triggerKind").GetString(), item.GetProperty("reportName").GetString())
            .ShouldBe((stored.Event, "Event", "Trade Confirmation"));
    }
}
