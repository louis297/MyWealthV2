using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R4: the Performance Report takes a batch too, with two required dates; <c>everyCustomer</c> on
/// the report item of <c>GET /reports</c>.</summary>
[Parallelizable]
public class PerformanceReportBatchTests : TestBase
{
    [Test]
    public async Task TheReportItem_SaysWhichReportsTakeABatch()
    {
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        foreach (var reportId in new[] { StatementId, PerformanceId, TransactionsId, AdviserBalancesId })
        {
            await GrantAsync(tenant.PublicId, reportId);
        }

        var response = await TenantHttp.Send(HttpMethod.Get, "/reports", tokens.AccessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.EnumerateArray()
            .Select(item => (item.GetProperty("code").GetString(), item.GetProperty("everyCustomer").GetBoolean()))
            .ShouldBe([
                ("adviser-balances", false),
                ("customer-performance", true),
                ("customer-statement", true),
                ("customer-transactions", false)
            ]);
    }

    // R32: the automatic reports of a Customer list both, by name.
    [Test]
    public async Task TheAutomaticReports_ListBothReports()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, StatementId);
        await GrantAsync(tenant.PublicId, PerformanceId);

        await TurnAsync(tokens.AccessToken, customer.PublicId, PerformanceId, enabled: true);

        (await ReadAutomaticReportsAsync(tokens.AccessToken, customer.PublicId)).ShouldBe([
            (StatementId, "Customer Statement", false, false),
            (PerformanceId, "Performance Report", true, true)
        ]);
    }

    // R5: both dates are required on a batch of the Performance Report.
    [Test]
    public async Task ABatchOfThePerformanceReport_TakesTwoRequiredDays()
    {
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, PerformanceId);
        await ValuationRunDb.RunAsync(tenant.Id, ValuationRunDb.LastFinalDay);
        var to = ValuationRunDb.LastFinalDay.ToString("yyyy-MM-dd");

        var errors = await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(tokens.AccessToken, PerformanceId, new { to }));
        errors["from"].ShouldBe(["from is required."]);

        var batchId = await QueueBatchAsync(tokens.AccessToken, PerformanceId, new { from = "2026-07-01", to });
        (await ReadBatchAsync(batchId)).ParametersJson.ShouldBe($$"""{"from":"2026-07-01","to":"{{to}}"}""");
    }

    // R8: the job makes the Performance Report of each Customer as a request for that Customer would.
    [Test]
    public async Task TheJob_MakesThePerformanceReportOfEachCustomer()
    {
        var w = await BatchWorld.CreateAsync();
        await GrantAsync(w.World.Tenant.PublicId, PerformanceId);
        await TurnAsync(w.Token, w.Ned.PublicId, PerformanceId, enabled: true);
        var batchId = await StoreBatchAsync(w.TenantId, PerformanceId, BatchWorld.Period, w.AdminId);

        await RunBatchAsync(batchId, BatchWorld.RunAt);

        var item = (await ItemsAsync(batchId)).Single();
        item.CustomerId.ShouldBe(w.Ned.PublicId);
        item.Parameters.ShouldBe($$"""{"customerId":"{{w.Ned.PublicId}}","from":"2026-06-15","to":"2026-07-05"}""");
        item.Status.ShouldBe("Succeeded", item.ErrorMessage);
    }

    // R18: a schedule for every Customer of the Performance Report.
    [Test]
    public async Task AScheduleForEveryCustomer_OfThePerformanceReport_Is201()
    {
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, PerformanceId);

        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", tokens.AccessToken,
            new { reportId = PerformanceId, everyCustomer = true, parameters = new { period = "LastMonth" }, cron = "0 9 3 * *", isActive = true });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }
}
