using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R1, R11, R16, R23–R25: the batches, one batch and its items, and the two-tenant isolation.</summary>
[Parallelizable]
public class GetReportBatchesTests : TestBase
{
    [Test]
    public async Task WithoutBearer_TheThreeReadsAre401WithoutRedirect()
    {
        var id = Guid.NewGuid();
        foreach (var path in new[] { "/reports/batches", $"/reports/batches/{id}", $"/reports/batches/{id}/items" })
        {
            var response = await GetAsync(null, path);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        var tokens = new[]
        {
            (await TestApp.IssueAccessTokenAsync(w.World.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(w.Ned)).AccessToken,
            (await TenantHttp.SignInSystemAdmin()).AccessToken
        };

        foreach (var token in tokens)
        {
            foreach (var path in new[] { "/reports/batches", $"/reports/batches/{batchId}", $"/reports/batches/{batchId}/items" })
            {
                (await GetAsync(token, path)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }
        }
    }

    // R11, R24: the batch of §1.1 at each moment: waiting, running, ended with a failure.
    [Test]
    public async Task OneBatch_ItsStatusAndCounts_AtEachMoment()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);

        var queued = await ReadAsync(w.Token, $"/reports/batches/{batchId}");
        queued.GetProperty("id").GetGuid().ShouldBe(batchId);
        queued.GetProperty("reportId").GetGuid().ShouldBe(StatementId);
        queued.GetProperty("reportName").GetString().ShouldBe("Customer Statement");
        queued.GetProperty("parameters").GetRawText().ShouldBe(BatchWorld.Period);
        queued.GetProperty("triggerKind").GetString().ShouldBe("Manual");
        queued.GetProperty("triggeredBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        queued.GetProperty("scheduleId").ValueKind.ShouldBe(JsonValueKind.Null);
        queued.GetProperty("startedAt").ValueKind.ShouldBe(JsonValueKind.Null);
        Counts(queued).ShouldBe(("Queued", 0, 0, 0, 0, 0));

        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var ended = await ReadAsync(w.Token, $"/reports/batches/{batchId}");
        ended.GetProperty("startedAt").ValueKind.ShouldBe(JsonValueKind.String);
        Counts(ended).ShouldBe(("CompletedWithFailures", 2, 0, 0, 1, 1));

        var items = await ItemsAsync(batchId);
        await SetStatusAsync(items[1].ExecutionId, "Running");
        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).ShouldBe(("Running", 2, 0, 1, 0, 1));
        await SetStatusAsync(items[0].ExecutionId, "Queued");
        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).ShouldBe(("Running", 2, 1, 1, 0, 0));
        await SetStatusAsync(items[0].ExecutionId, "Succeeded");
        await SetStatusAsync(items[1].ExecutionId, "Succeeded");
        Counts(await ReadAsync(w.Token, $"/reports/batches/{batchId}")).ShouldBe(("Completed", 2, 0, 0, 2, 0));
    }

    // R11, R12: a batch with no item is Completed; one whose start failed is Failed.
    [Test]
    public async Task ABatchWithNoItem_IsCompleted_AndOneWhoseStartFailed_IsFailed()
    {
        var w = await BatchWorld.CreateAsync();
        await TurnAsync(w.Token, w.Ned.PublicId, StatementId, enabled: false);
        await TurnAsync(w.Token, w.Ava.PublicId, StatementId, enabled: false);
        var empty = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        var broken = await StoreBatchAsync(w.TenantId, StatementId, "not a snapshot", w.AdminId);

        await RunBatchAsync(empty, BatchWorld.RunAt);
        await RunBatchAsync(broken, BatchWorld.RunAt);

        Counts(await ReadAsync(w.Token, $"/reports/batches/{empty}")).ShouldBe(("Completed", 0, 0, 0, 0, 0));
        var failed = await ReadAsync(w.Token, $"/reports/batches/{broken}");
        Counts(failed).ShouldBe(("Failed", 0, 0, 0, 0, 0));
        failed.TryGetProperty("startError", out _).ShouldBeFalse();
    }

    // R16, R25: by the Customer's name, with the reason of a refusal; the status filter.
    [Test]
    public async Task TheItems_ByName_WithTheReasonOfARefusal_AndTheFilter()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        var rows = await ItemsAsync(batchId);

        var all = await ReadAsync(w.Token, $"/reports/batches/{batchId}/items");
        all.GetProperty("totalCount").GetInt32().ShouldBe(2);
        Items(all).ShouldBe([
            (w.Ava.PublicId, "Ava Early", rows[0].ExecutionId, "Failed", (string?)"Refused", (string?)BatchWorld.Refusal),
            (w.Ned.PublicId, w.Ned.Name, rows[1].ExecutionId, "Succeeded", null, null)
        ]);

        Items(await ReadAsync(w.Token, $"/reports/batches/{batchId}/items?status=Failed")).Select(item => item.CustomerId)
            .ShouldBe([w.Ava.PublicId]);
        Items(await ReadAsync(w.Token, $"/reports/batches/{batchId}/items?status=Succeeded")).Select(item => item.CustomerId)
            .ShouldBe([w.Ned.PublicId]);
        Items(await ReadAsync(w.Token, $"/reports/batches/{batchId}/items?status=Queued")).ShouldBeEmpty();
        var page = await ReadAsync(w.Token, $"/reports/batches/{batchId}/items?page=2&pageSize=1");
        Items(page).Select(item => item.CustomerId).ShouldBe([w.Ned.PublicId]);
        (page.GetProperty("page").GetInt32(), page.GetProperty("pageSize").GetInt32()).ShouldBe((2, 1));

        var errors = await CorporateActionHttp.ErrorsAsync(await GetAsync(w.Token, $"/reports/batches/{batchId}/items?status=Waiting"));
        errors.Keys.ShouldBe(["Status"]);
    }

    // R16: a Faulted execution shows no text.
    [Test]
    public async Task AFaultedItem_HasNoReason()
    {
        var w = await BatchWorld.CreateAsync();
        var batchId = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(batchId, BatchWorld.RunAt);
        await SetFaultedAsync((await ItemsAsync(batchId))[0].ExecutionId);

        var ava = Items(await ReadAsync(w.Token, $"/reports/batches/{batchId}/items?status=Failed")).Single();

        (ava.FailureKind, ava.FailureReason).ShouldBe(("Faulted", (string?)null));
    }

    // R23: newest first, the filter of a report, paging, and a reportId that is no GUID.
    [Test]
    public async Task TheList_NewestFirst_WithTheReportFilterAndPaging()
    {
        var w = await BatchWorld.CreateAsync();
        var first = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        var second = await StoreBatchAsync(w.TenantId, StatementId, BatchWorld.Period, w.AdminId);
        await RunBatchAsync(first, BatchWorld.RunAt);

        var list = await ReadAsync(w.Token, "/reports/batches");
        Ids(list).ShouldBe([second, first]);
        list.GetProperty("totalCount").GetInt32().ShouldBe(2);
        Counts(list.GetProperty("items")[1]).ShouldBe(("CompletedWithFailures", 2, 0, 0, 1, 1));
        Counts(list.GetProperty("items")[0]).ShouldBe(("Queued", 0, 0, 0, 0, 0));

        Ids(await ReadAsync(w.Token, $"/reports/batches?reportId={StatementId}")).ShouldBe([second, first]);
        Ids(await ReadAsync(w.Token, $"/reports/batches?reportId={PerformanceId}")).ShouldBeEmpty();
        Ids(await ReadAsync(w.Token, "/reports/batches?page=2&pageSize=1")).ShouldBe([first]);
        (await GetAsync(w.Token, "/reports/batches?reportId=quarter")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AnUnknownId_Is404()
    {
        var w = await BatchWorld.CreateAsync();
        var id = Guid.NewGuid();

        (await GetAsync(w.Token, $"/reports/batches/{id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(w.Token, $"/reports/batches/{id}/items")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    // R1: another Tenant's batch is 404 and not listed; a batch makes no execution for another Tenant's Customer.
    [Test]
    public async Task TwoTenants_TheOtherTenantsBatchIs404_AndABatchReachesNoCustomerOfAnother()
    {
        var north = await BatchWorld.CreateAsync();
        var (southTenant, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await GrantAsync(southTenant.PublicId, StatementId);
        await OpenCustodialAsync(southTokens.AccessToken, southCustomer.PublicId, "NZD", Jun(20));
        await TurnAsync(southTokens.AccessToken, southCustomer.PublicId, StatementId, enabled: true);
        var southBatch = await StoreBatchAsync(southTenant.Id, StatementId, BatchWorld.Period, await PersonIdAsync("tess@south.example"));
        var northBatch = await StoreBatchAsync(north.TenantId, StatementId, BatchWorld.Period, north.AdminId);

        await RunBatchAsync(northBatch, BatchWorld.RunAt);

        (await ItemsAsync(northBatch)).Select(item => item.CustomerId).ShouldBe([north.Ava.PublicId, north.Ned.PublicId]);
        (await ExecutionCountAsync(southTenant.Id)).ShouldBe(0);
        (await GetAsync(north.Token, $"/reports/batches/{southBatch}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await GetAsync(north.Token, $"/reports/batches/{southBatch}/items")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Ids(await ReadAsync(north.Token, "/reports/batches")).ShouldBe([northBatch]);
        Ids(await ReadAsync(southTokens.AccessToken, "/reports/batches")).ShouldBe([southBatch]);
        (await GetAsync(southTokens.AccessToken, $"/reports/batches/{northBatch}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static List<Guid> Ids(JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();

    private static List<(Guid CustomerId, string CustomerName, Guid ExecutionId, string Status, string? FailureKind, string? FailureReason)> Items(
        JsonElement list) =>
        list.GetProperty("items").EnumerateArray()
            .Select(item => (
                item.GetProperty("customerId").GetGuid(),
                item.GetProperty("customerName").GetString()!,
                item.GetProperty("executionId").GetGuid(),
                item.GetProperty("status").GetString()!,
                item.GetProperty("failureKind").GetString(),
                item.GetProperty("failureReason").GetString()))
            .ToList();

    private static async Task SetStatusAsync(Guid executionId, string status)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [ReportExecutions] SET [Status] = {status}, [FailureKind] = NULL WHERE [PublicId] = {executionId};
            """);
    }

    private static async Task SetFaultedAsync(Guid executionId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [ReportExecutions] SET [FailureKind] = N'Faulted' WHERE [PublicId] = {executionId}");
    }
}
