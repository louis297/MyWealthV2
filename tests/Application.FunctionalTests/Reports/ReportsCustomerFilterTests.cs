using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>
/// reports R18 (adviser-portal-page-structure PS24, "Server part"): <c>GET /reports/executions</c> and
/// <c>GET /reports/schedules</c> take an optional <c>customerId</c>, a filter inside what the caller can see.
/// </summary>
[Parallelizable]
public class ReportsCustomerFilterTests : TestBase
{
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    private static readonly Guid AdviserBalancesId = Guid.Parse("5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22");

    [Test]
    public async Task Executions_CustomerId_KeepsTheRunsOfThatCustomer_AcrossPages()
    {
        var world = await CreateWorldAsync("filter-runs-pages");
        var now = DateTimeOffset.UtcNow;
        var jackRuns = new List<Guid>();
        for (var index = 0; index < 21; index++)
        {
            jackRuns.Add(await InsertCustomerExecutionAsync(world.North.Id, world.Jack.PublicId, now.AddMinutes(-2 * index)));
        }

        var miaRun = await InsertCustomerExecutionAsync(world.North.Id, world.Mia.PublicId, now.AddMinutes(-1));
        await InsertBookExecutionAsync(world.North.Id, world.Ann.PublicId, now.AddMinutes(-3));

        var first = await ReadExecutionsAsync(world.AdminToken, $"?customerId={world.Jack.PublicId}");
        first.TotalCount.ShouldBe(21);
        first.Ids.ShouldBe(jackRuns.Take(20).ToList());
        first.Ids.ShouldNotContain(miaRun);

        var second = await ReadExecutionsAsync(world.AdminToken, $"?customerId={world.Jack.PublicId}&page=2");
        second.TotalCount.ShouldBe(21);
        second.Ids.ShouldBe([jackRuns[20]]);

        var mia = await ReadExecutionsAsync(world.AdminToken, $"?customerId={world.Mia.PublicId}");
        mia.TotalCount.ShouldBe(1);
        mia.Ids.ShouldBe([miaRun]);
    }

    [Test]
    public async Task Executions_CustomerId_JoinsReportIdAndScope()
    {
        var world = await CreateWorldAsync("filter-runs-join");
        var now = DateTimeOffset.UtcNow;
        var jackRun = await InsertCustomerExecutionAsync(world.North.Id, world.Jack.PublicId, now);
        await InsertCustomerExecutionAsync(world.North.Id, world.Mia.PublicId, now.AddMinutes(-1));
        await InsertBookExecutionAsync(world.North.Id, world.Ann.PublicId, now.AddMinutes(-2));

        var byReport = await ReadExecutionsAsync(
            world.AdminToken, $"?customerId={world.Jack.PublicId}&reportId={CustomerTransactionsId}");
        byReport.Ids.ShouldBe([jackRun]);
        byReport.TotalCount.ShouldBe(1);

        var otherReport = await ReadExecutionsAsync(
            world.AdminToken, $"?customerId={world.Jack.PublicId}&reportId={AdviserBalancesId}");
        otherReport.Ids.ShouldBeEmpty();
        otherReport.TotalCount.ShouldBe(0);

        var byScope = await ReadExecutionsAsync(world.AdminToken, $"?scope=Customer&customerId={world.Jack.PublicId}");
        byScope.Ids.ShouldBe([jackRun]);

        var book = await ReadExecutionsAsync(world.AdminToken, $"?scope=Book&customerId={world.Jack.PublicId}");
        book.Ids.ShouldBeEmpty();
        book.TotalCount.ShouldBe(0);
    }

    [Test]
    public async Task Executions_NoCustomerId_ListsAsBefore()
    {
        var world = await CreateWorldAsync("filter-runs-none");
        var now = DateTimeOffset.UtcNow;
        var jackRun = await InsertCustomerExecutionAsync(world.North.Id, world.Jack.PublicId, now);
        var miaRun = await InsertCustomerExecutionAsync(world.North.Id, world.Mia.PublicId, now.AddMinutes(-1));
        var bookRun = await InsertBookExecutionAsync(world.North.Id, world.Ann.PublicId, now.AddMinutes(-2));

        var all = await ReadExecutionsAsync(world.AdminToken);
        all.Ids.ShouldBe([jackRun, miaRun, bookRun]);
        all.TotalCount.ShouldBe(3);

    }

    [Test]
    public async Task Executions_CustomerIdTheCallerCannotSee_IsAnEmptyList()
    {
        var world = await CreateWorldAsync("filter-runs-hidden");
        var now = DateTimeOffset.UtcNow;
        var jackRun = await InsertCustomerExecutionAsync(world.North.Id, world.Jack.PublicId, now);
        await InsertCustomerExecutionAsync(world.North.Id, world.Raj.PublicId, now.AddMinutes(-1));
        await InsertCustomerExecutionAsync(world.South.Id, world.SouthJack.PublicId, now.AddMinutes(-2));

        var annToken = (await TestApp.IssueAccessTokenAsync(world.Ann)).AccessToken;
        (await ReadExecutionsAsync(annToken, $"?customerId={world.Jack.PublicId}")).Ids.ShouldBe([jackRun]);
        var unassigned = await ReadExecutionsAsync(annToken, $"?customerId={world.Raj.PublicId}");
        unassigned.Ids.ShouldBeEmpty();
        unassigned.TotalCount.ShouldBe(0);
        (await ReadExecutionsAsync(annToken, $"?customerId={world.SouthJack.PublicId}")).Ids.ShouldBeEmpty();

        var adminOtherTenant = await ReadExecutionsAsync(world.AdminToken, $"?customerId={world.SouthJack.PublicId}");
        adminOtherTenant.Ids.ShouldBeEmpty();
        adminOtherTenant.TotalCount.ShouldBe(0);
        (await ReadExecutionsAsync(world.AdminToken, $"?customerId={Guid.NewGuid()}")).Ids.ShouldBeEmpty();
        (await ReadExecutionsAsync(world.AdminToken, $"?customerId={world.Ann.PublicId}")).Ids.ShouldBeEmpty();

        var jackToken = (await TestApp.IssueAccessTokenAsync(world.Jack)).AccessToken;
        (await ReadExecutionsAsync(jackToken, $"?customerId={world.Jack.PublicId}")).Ids.ShouldBe([jackRun]);
        (await ReadExecutionsAsync(jackToken, $"?customerId={world.Raj.PublicId}")).Ids.ShouldBeEmpty();
    }

    [Test]
    public async Task Executions_CustomerIdThatIsNotAGuid_IsABadRequest()
    {
        var world = await CreateWorldAsync("filter-runs-guid");

        var response = await GetAsync("/reports/executions?customerId=not-a-guid", world.AdminToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var empty = await GetAsync("/reports/executions?customerId=", world.AdminToken);
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Schedules_CustomerId_KeepsTheSchedulesOfThatCustomer()
    {
        var world = await CreateWorldAsync("filter-schedules");
        var jackDaily = await CreateCustomerScheduleAsync(world.AdminToken, world.Jack.PublicId, "0 9 * * *", true);
        var miaDaily = await CreateCustomerScheduleAsync(world.AdminToken, world.Mia.PublicId, "0 9 * * *", true);
        var jackDisabled = await CreateCustomerScheduleAsync(world.AdminToken, world.Jack.PublicId, "0 7 * * 1", false);
        var book = await CreateBookScheduleAsync(world.AdminToken, world.Ann.PublicId);

        (await ReadSchedulesAsync(world.AdminToken)).ShouldBe([jackDaily, miaDaily, jackDisabled, book]);
        (await ReadSchedulesAsync(world.AdminToken, $"?customerId={world.Jack.PublicId}")).ShouldBe([jackDaily, jackDisabled]);
        (await ReadSchedulesAsync(world.AdminToken, $"?scope=Customer&customerId={world.Mia.PublicId}")).ShouldBe([miaDaily]);
        (await ReadSchedulesAsync(world.AdminToken, $"?scope=Book&customerId={world.Jack.PublicId}")).ShouldBeEmpty();
    }

    [Test]
    public async Task Schedules_CustomerIdTheCallerCannotSee_IsAnEmptyList()
    {
        var world = await CreateWorldAsync("filter-schedules-hidden");
        var jackDaily = await CreateCustomerScheduleAsync(world.AdminToken, world.Jack.PublicId, "0 9 * * *", true);
        await CreateCustomerScheduleAsync(world.AdminToken, world.Raj.PublicId, "0 9 * * *", true);
        await CreateCustomerScheduleAsync(world.SouthAdminToken, world.SouthJack.PublicId, "0 9 * * *", true);

        var annToken = (await TestApp.IssueAccessTokenAsync(world.Ann)).AccessToken;
        (await ReadSchedulesAsync(annToken, $"?customerId={world.Jack.PublicId}")).ShouldBe([jackDaily]);
        (await ReadSchedulesAsync(annToken, $"?customerId={world.Raj.PublicId}")).ShouldBeEmpty();
        (await ReadSchedulesAsync(annToken, $"?customerId={world.SouthJack.PublicId}")).ShouldBeEmpty();
        (await ReadSchedulesAsync(world.AdminToken, $"?customerId={world.SouthJack.PublicId}")).ShouldBeEmpty();
        (await ReadSchedulesAsync(world.AdminToken, $"?customerId={Guid.NewGuid()}")).ShouldBeEmpty();

        var jackToken = (await TestApp.IssueAccessTokenAsync(world.Jack)).AccessToken;
        (await ReadSchedulesAsync(jackToken, $"?customerId={world.Raj.PublicId}")).ShouldBeEmpty();
    }

    [Test]
    public async Task Schedules_CustomerIdThatIsNotAGuid_IsABadRequest()
    {
        var world = await CreateWorldAsync("filter-schedules-guid");

        (await GetAsync("/reports/schedules?customerId=not-a-guid", world.AdminToken)).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await GetAsync("/reports/schedules?customerId=", world.AdminToken)).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<List<Guid>> ReadSchedulesAsync(string accessToken, string query = "")
    {
        var response = await GetAsync("/reports/schedules" + query, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
    }

    private static Task<Guid> CreateCustomerScheduleAsync(string accessToken, Guid customerId, string cron, bool isActive) =>
        CreateScheduleAsync(
            accessToken,
            new
            {
                reportId = CustomerTransactionsId,
                parameters = new { customerId, from = "2026-01-01", to = "2026-03-31" },
                cron,
                isActive
            });

    private static Task<Guid> CreateBookScheduleAsync(string accessToken, Guid adviserId) =>
        CreateScheduleAsync(
            accessToken,
            new
            {
                reportId = AdviserBalancesId,
                parameters = new { adviserId, includeClosedAccounts = false },
                cron = "0 8 * * *",
                isActive = true
            });

    private static async Task<Guid> CreateScheduleAsync(string accessToken, object body)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", accessToken, body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>
    /// Two firms. North: a TenantAdmin, Ann with Jack and Mia, Ben with Raj. South: its own Jack, of its own Adviser.
    /// Both are granted Customer Transactions and Adviser Balances.
    /// </summary>
    private static async Task<World> CreateWorldAsync(string code)
    {
        var north = await TestApp.CreateTenantAsync($"North {code}", $"north-{code}");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", $"tess@north-{code}", "Password1!", north.Id);
        var ann = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", $"ann@north-{code}", "Password1!", north.Id);
        var ben = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ben", $"ben@north-{code}", "Password1!", north.Id);
        var jack = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Jack", $"jack@north-{code}", "Password1!", north.Id, ann.Id);
        var mia = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Mia", $"mia@north-{code}", "Password1!", north.Id, ann.Id);
        var raj = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Raj", $"raj@north-{code}", "Password1!", north.Id, ben.Id);
        var south = await TestApp.CreateTenantAsync($"South {code}", $"south-{code}");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Sue", $"sue@south-{code}", "Password1!", south.Id);
        var sol = await TestApp.CreatePersonAsync(UserRole.Adviser, "Sol", $"sol@south-{code}", "Password1!", south.Id);
        var southJack = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Jack", $"jack@south-{code}", "Password1!", south.Id, sol.Id);
        await GrantAsync(north.PublicId);
        await GrantAsync(south.PublicId);

        var admin = await FunctionalTestSetup.Oidc.SignInAsync($"tess@north-{code}", "Password1!", $"north-{code}");
        var southAdmin = await FunctionalTestSetup.Oidc.SignInAsync($"sue@south-{code}", "Password1!", $"south-{code}");
        return new World(north, south, admin.AccessToken, southAdmin.AccessToken, ann, ben, jack, mia, raj, southJack);
    }

    private static async Task<(int TotalCount, List<Guid> Ids)> ReadExecutionsAsync(string accessToken, string query = "")
    {
        var response = await GetAsync("/reports/executions" + query, accessToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        return (
            root.GetProperty("totalCount").GetInt32(),
            root.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList());
    }

    private static Task<HttpResponseMessage> GetAsync(string path, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return FunctionalTestSetup.WebClient.SendAsync(request);
    }

    private static Task<Guid> InsertCustomerExecutionAsync(int tenantId, Guid customerId, DateTimeOffset created) =>
        InsertExecutionAsync(
            tenantId,
            "customer-transactions",
            $$"""{"customerId":"{{customerId}}","from":"2026-01-01","to":"2026-03-31","includeClosedAccounts":false}""",
            created);

    private static Task<Guid> InsertBookExecutionAsync(int tenantId, Guid adviserId, DateTimeOffset created) =>
        InsertExecutionAsync(
            tenantId,
            "adviser-balances",
            $$"""{"adviserId":"{{adviserId}}","includeClosedAccounts":false}""",
            created);

    private static async Task<Guid> InsertExecutionAsync(int tenantId, string reportCode, string parameters, DateTimeOffset created)
    {
        var executionId = Guid.NewGuid();
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reportId = await db.Reports.Where(row => row.Code == reportCode).Select(row => row.Id).SingleAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO [ReportExecutions]
                ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson],
                 [Created], [CreatedBy], [LastModified], [LastModifiedBy])
            VALUES
                ({executionId}, {reportId}, {tenantId}, N'Manual', N'Queued', {parameters},
                 {created}, N'test', {created}, N'test')
            """);
        return executionId;
    }

    private static async Task GrantAsync(Guid tenantId)
    {
        var system = await TenantHttp.SignInSystemAdmin();
        foreach (var reportId in new[] { CustomerTransactionsId, AdviserBalancesId })
        {
            var response = await TenantHttp.Send(
                HttpMethod.Post,
                $"/tenants/{tenantId}/reports",
                system.AccessToken,
                new { reportId });
            response.StatusCode.ShouldBe(HttpStatusCode.Created);
        }
    }

    private sealed record World(
        Tenant North,
        Tenant South,
        string AdminToken,
        string SouthAdminToken,
        User Ann,
        User Ben,
        User Jack,
        User Mia,
        User Raj,
        User SouthJack);
}
