using System.Net;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.AdviceDocuments.AdviceDocumentHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>Advice-document R1, R2, R8, R31 to R33: who reads a document of an advice record, and where.</summary>
[Parallelizable]
public class AdviceDocumentAccessTests : TestBase
{
    [SetUp]
    public void ClearScheduler() => Scheduler.Clear();

    // R8: the trade confirmation has a choice per Customer, and this report has none.
    [Test]
    public async Task TheAutomaticReportsOfACustomer_LeaveTheReportOff_AndNobodyTurnsItOnOrOff()
    {
        var world = await GrantedAsync();
        await BatchHttp.GrantAsync(world.Tenant.PublicId, BatchHttp.TradeConfirmationId);
        var token = world.TenantAdmin.AccessToken;

        (await BatchHttp.ReadAutomaticReportsAsync(token, world.Customer.PublicId)).Select(row => row.ReportId)
            .ShouldBe([BatchHttp.TradeConfirmationId]);
        foreach (var enabled in new[] { true, false })
        {
            await BatchHttp.SetAutomaticReportAsync(token, world.Customer.PublicId, ReportId, new { enabled })
                .ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    // R1: an event makes the document, and nothing else.
    [Test]
    public async Task ARequest_ASchedule_AndABatchOfTheReport_AreNotFound()
    {
        var world = await GrantedAsync();
        var token = world.TenantAdmin.AccessToken;
        var parameters = new { customerId = world.Customer.PublicId };

        await TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ReportId, parameters })
            .ShouldBeAsync(HttpStatusCode.NotFound);
        await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", token,
                new { reportId = ReportId, parameters, cron = "0 3 1 7 *", isActive = true })
            .ShouldBeAsync(HttpStatusCode.NotFound);
        await BatchHttp.RequestBatchAsync(token, ReportId, new { }).ShouldBeAsync(HttpStatusCode.NotFound);
    }
}
