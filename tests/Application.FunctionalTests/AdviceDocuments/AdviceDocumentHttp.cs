using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Reports;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.AdviceDocuments;

/// <summary>What the tests of docs/features/advice-document.md share.</summary>
internal static class AdviceDocumentHttp
{
    public static readonly Guid ReportId = Guid.Parse("b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45");

    public const string Code = "customer-advice-document";

    public static RecordingReportScheduler Scheduler =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>();

    /// <summary>A firm with the report granted.</summary>
    public static async Task<NominatedWorld> GrantedAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await BatchHttp.GrantAsync(world.Tenant.PublicId, ReportId);
        return world;
    }

    /// <summary>A record that the Adviser of the Customer gave, with <paramref name="recommendations"/>.</summary>
    public static async Task<Guid> GivenAsync(
        NominatedWorld world, User? customer = null, string title = AdviceHttp.Title, Guid? replaces = null,
        params JsonObject[] recommendations)
    {
        var body = AdviceHttp.Body(recommendations);
        body["title"] = title;
        if (replaces is { } earlier)
        {
            body["replaces"] = earlier;
            body["changeFromEarlier"] = "You now have ten years less to invest.";
        }

        var (token, of) = (world.TenantAdmin.AccessToken, (customer ?? world.Customer).PublicId);
        var record = await AdviceHttp.OpenAsync(token, of, body);
        await AdviceHttp.GiveAsync(token, of, record);
        return record;
    }

    /// <summary>The executions of the report in the Tenant, oldest first.</summary>
    public static Task<List<ReportExecution>> ExecutionsAsync(int tenantId) => AdviceHttp.InDatabaseAsync(db =>
        db.ReportExecutions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && db.Reports.Any(report => report.Id == row.ReportId && report.Code == Code))
            .OrderBy(row => row.Id)
            .ToListAsync());

    /// <summary>Runs the report job of an execution, as the worker does.</summary>
    public static Task RunAsync(Guid executionId) => FixedClockReportJob.ExecuteAsync(executionId, DateTimeOffset.UtcNow);

    /// <summary>The fields of a snapshot by name, asserted to be the two of R7.</summary>
    public static (Guid CustomerId, Guid AdviceRecordId) SnapshotOf(ReportExecution execution)
    {
        using var json = JsonDocument.Parse(execution.ParametersJson);
        AdviceHttp.Names(json.RootElement).ShouldBe(["customerId", "adviceRecordId"]);
        return (json.RootElement.GetProperty("customerId").GetGuid(), json.RootElement.GetProperty("adviceRecordId").GetGuid());
    }

    public static Task<HttpResponseMessage> DownloadAsync(string? token, Guid executionId) =>
        AdviceHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}/download", token);

    public static Task WithdrawAsync(NominatedWorld world, Guid record) =>
        AdviceHttp.ActAsync(
                world.TenantAdmin.AccessToken, world.Customer.PublicId, record, "withdraw", new JsonObject { ["note"] = "Given by mistake." })
            .ShouldBeAsync(HttpStatusCode.NoContent);
}
