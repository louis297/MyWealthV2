using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance.PerformanceReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Report-schedule-period R1, R13, R14: a schedule of the Performance Report, by a schedule period, with who
/// may make one and the two-tenant isolation of its Customer.</summary>
[Parallelizable]
public class ScheduleCustomerPerformanceTests : TestBase
{
    private const string QuarterlyCron = "0 9 3 1,4,7,10 *";

    [SetUp]
    public void ClearScheduler()
    {
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();
    }

    private static async Task<CustomerPerformanceWorld> WorldAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        return world;
    }

    [Test]
    public async Task TheTenantAdminAndTheAssignedAdviser_ScheduleTheReport_AndTheListKeepsThePeriod()
    {
        var world = await WorldAsync();
        var adviser = (await TestApp.IssueAccessTokenAsync(world.Adviser)).AccessToken;

        foreach (var (token, period) in new[] { (world.Token, "LastQuarter"), (adviser, "LastMonth") })
        {
            var created = await CreateAsync(token, new { customerId = world.Customer.PublicId, period });

            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
            using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            var scheduleId = json.RootElement.GetProperty("id").GetGuid();
            var item = await ListedAsync(token, scheduleId);
            item.GetProperty("reportId").GetGuid().ShouldBe(ReportId);
            item.GetProperty("parameters").GetRawText()
                .ShouldBe($$"""{"customerId":"{{world.Customer.PublicId}}","period":"{{period}}"}""");
            FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring
                .ShouldContain((scheduleId, QuarterlyCron));
        }
    }

    [Test]
    public async Task EachBadParameter_Is400AtItsField_AndRegistersNothing()
    {
        var world = await WorldAsync();
        var (token, customerId) = (world.Token, world.Customer.PublicId);

        (await ErrorsAsync(await CreateAsync(token, new { customerId })))
            .ShouldBeError("period", "period is required.");
        (await ErrorsAsync(await CreateAsync(token, new { customerId, from = "2026-06-15", to = "2026-06-30" })))
            .ShouldBeError("period", "A schedule of this report takes period, not from and to.");
        (await ErrorsAsync(await CreateAsync(token, new { customerId, period = "LastQuarter", to = "2026-06-30" })))
            .ShouldBeError("period", "A schedule of this report takes period, not from and to.");
        (await ErrorsAsync(await CreateAsync(token, new { customerId, period = "Quarterly" })))
            .ShouldBeError("period", "period must be LastMonth, LastQuarter, LastHalfYear or LastYear.");
        (await ErrorsAsync(await CreateAsync(token, new { customerId, period = 1 })))
            .ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(await CreateAsync(token, new { period = "LastMonth" })))
            .ShouldBeError("customerId", "customerId is required.");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Recurring.ShouldBeEmpty();
    }

    [Test]
    public async Task ACustomerWithNoCustodialAccount_Is400_AndOneNotValuedYet_IsScheduled()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId);
        var token = tokens.AccessToken;

        (await ErrorsAsync(await CreateAsync(token, new { customerId = customer.PublicId, period = "LastQuarter" })))
            .ShouldBeError("customerId", "A performance report is made for a customer with an account held on the platform.");

        await CustomerPerformanceDb.OpenCustodialAsync(token, customer.PublicId, "NZD", new DateOnly(2026, 6, 15));
        (await CreateAsync(token, new { customerId = customer.PublicId, period = "LastQuarter" }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task AnUnassignedAdviserAnotherTenantsCustomerAndACustomer_AreRefused_OnCreateAndOnUpdate()
    {
        var world = await WorldAsync();
        var otherAdviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bea", "bea@north.example", "Password1!", world.Tenant.Id);
        var unassigned = (await TestApp.IssueAccessTokenAsync(otherAdviser)).AccessToken;
        var customer = (await TestApp.IssueAccessTokenAsync(world.Customer)).AccessToken;
        var (southTenant, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await GrantAsync(southTenant.PublicId);
        await CustomerPerformanceDb.OpenCustodialAsync(southTokens.AccessToken, southCustomer.PublicId, "NZD", new DateOnly(2026, 6, 15));
        var mine = new { customerId = world.Customer.PublicId, period = "LastQuarter" };
        var south = new { customerId = southCustomer.PublicId, period = "LastQuarter" };

        (await CreateAsync(unassigned, mine)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CreateAsync(world.Token, south)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await CreateAsync(customer, mine)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CreateAsync(world.Token, new { customerId = world.Adviser.PublicId, period = "LastQuarter" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var created = await CreateAsync(world.Token, mine);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var scheduleId = json.RootElement.GetProperty("id").GetGuid();
        var rowVersion = (await ListedAsync(world.Token, scheduleId)).GetProperty("rowVersion").GetString()!;

        (await UpdateAsync(unassigned, scheduleId, mine, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UpdateAsync(world.Token, scheduleId, south, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UpdateAsync(customer, scheduleId, mine, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await UpdateAsync(southTokens.AccessToken, scheduleId, south, rowVersion)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ErrorsAsync(await UpdateAsync(world.Token, scheduleId, new { customerId = world.Customer.PublicId }, rowVersion)))
            .ShouldBeError("period", "period is required.");

        var updated = await UpdateAsync(world.Token, scheduleId, new { customerId = world.Customer.PublicId, period = "LastYear" }, rowVersion);
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent, await updated.Content.ReadAsStringAsync());
        (await ListedAsync(world.Token, scheduleId)).GetProperty("parameters").GetProperty("period").GetString().ShouldBe("LastYear");
    }

    [Test]
    public async Task TheScheduleList_ShowsTheScheduleToTheAssignedAdviser_AndNotToAnUnassignedOneOrAnotherTenant()
    {
        var world = await WorldAsync();
        var otherAdviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bea", "bea@north.example", "Password1!", world.Tenant.Id);
        var (_, _, _, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        var created = await CreateAsync(world.Token, new { customerId = world.Customer.PublicId, period = "LastQuarter" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var scheduleId = json.RootElement.GetProperty("id").GetGuid();

        (await ListedIdsAsync((await TestApp.IssueAccessTokenAsync(world.Adviser)).AccessToken)).ShouldContain(scheduleId);
        (await ListedIdsAsync($"/reports/schedules?scope=Customer&customerId={world.Customer.PublicId}", world.Token)).ShouldBe([scheduleId]);
        (await ListedIdsAsync((await TestApp.IssueAccessTokenAsync(otherAdviser)).AccessToken)).ShouldNotContain(scheduleId);
        (await ListedIdsAsync(southTokens.AccessToken)).ShouldNotContain(scheduleId);
    }

    private static Task<HttpResponseMessage> CreateAsync(string token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/schedules", token, new
        {
            reportId = ReportId,
            parameters,
            cron = QuarterlyCron,
            isActive = true
        });

    private static Task<HttpResponseMessage> UpdateAsync(string token, Guid scheduleId, object parameters, string rowVersion) =>
        TenantHttp.Send(HttpMethod.Put, $"/reports/schedules/{scheduleId}", token, new
        {
            reportId = ReportId,
            parameters,
            cron = QuarterlyCron,
            isActive = true,
            rowVersion
        });

    private static async Task<Dictionary<string, string[]>> ErrorsAsync(HttpResponseMessage response) =>
        await CorporateActions.CorporateActionHttp.ErrorsAsync(response);

    private static async Task<JsonElement> ListedAsync(string token, Guid scheduleId)
    {
        var list = await TenantHttp.Send(HttpMethod.Get, "/reports/schedules", token);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == scheduleId).Clone();
    }

    private static Task<List<Guid>> ListedIdsAsync(string token) => ListedIdsAsync("/reports/schedules", token);

    private static async Task<List<Guid>> ListedIdsAsync(string path, string token)
    {
        var list = await TenantHttp.Send(HttpMethod.Get, path, token);
        list.StatusCode.ShouldBe(HttpStatusCode.OK, await list.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
    }
}
