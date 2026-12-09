using System.Net;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation;

/// <summary>
/// Trade-confirmation R1: the report is in the catalog, listed like any granted active report, and has no request by
/// hand, no schedule and no batch.
/// </summary>
[Parallelizable]
public class TradeConfirmationCatalogTests : TestBase
{
    [Test]
    public async Task AGrantedReport_IsListed_WithTheTriggerEventOnly()
    {
        var world = await OrderWorld.CreateAsync();
        (await CatalogCodesAsync(world.TenantAdmin)).ShouldNotContain(Code);

        await GrantAsync(world.Tenant.PublicId);

        (await CatalogCodesAsync(world.TenantAdmin)).ShouldContain(Code);
        var catalog = await BatchHttp.ReadAsync(world.TenantAdmin, "/reports?scope=Customer");
        var item = catalog.EnumerateArray().Single(row => row.GetProperty("code").GetString() == Code);
        (item.GetProperty("id").GetGuid(), item.GetProperty("name").GetString(), item.GetProperty("scope").GetString())
            .ShouldBe((ReportId, "Trade Confirmation", "Customer"));
        item.GetProperty("allowedTriggers").EnumerateArray().Select(trigger => trigger.GetString()).ShouldBe(["event"]);
    }

    [Test]
    public async Task ARequestAScheduleAndABatch_Are404()
    {
        var world = await OrderWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        var parameters = new { customerId = world.Customer.PublicId };

        (await TenantHttp.Send(HttpMethod.Post, "/reports/request", world.TenantAdmin, new { reportId = ReportId, parameters }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.TenantAdmin,
                new { reportId = ReportId, parameters, cron = "0 9 3 1,4,7,10 *", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await BatchHttp.RequestBatchAsync(world.TenantAdmin, ReportId, new { })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await BatchHttp.ExecutionCountAsync(world.Tenant.Id)).ShouldBe(0);
    }
}
