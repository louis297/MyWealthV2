using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance.PerformanceReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;

/// <summary>Performance-report R7: who may request the report, see its execution and download it, and the two-tenant
/// isolation of the Customer and of the executions.</summary>
[Parallelizable]
public class RequestCustomerPerformanceAccessTests : TestBase
{
    private static async Task<CustomerPerformanceWorld> WorldAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        return world;
    }

    private static async Task RunAsync(Guid executionId)
    {
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(executionId);
    }

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestAsync(null, new { customerId = Guid.NewGuid() });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task TheTenantAdminTheAssignedAdviserAndTheCustomer_RequestSeeAndDownloadTheReport()
    {
        var world = await WorldAsync();
        var tokens = new[]
        {
            world.Token,
            (await TestApp.IssueAccessTokenAsync(world.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(world.Customer)).AccessToken
        };

        foreach (var token in tokens)
        {
            var executionId = await QueueAsync(token, new { customerId = world.Customer.PublicId, from = "2026-07-02" });
            await RunAsync(executionId);

            var execution = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", token);
            execution.StatusCode.ShouldBe(HttpStatusCode.OK, await execution.Content.ReadAsStringAsync());
            using (var json = JsonDocument.Parse(await execution.Content.ReadAsStringAsync()))
            {
                json.RootElement.GetProperty("status").GetString().ShouldBe("Succeeded");
            }

            var download = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}/download", token);
            download.StatusCode.ShouldBe(HttpStatusCode.OK);
            download.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
            (await download.Content.ReadAsByteArrayAsync()).Take(4).ShouldBe("%PDF"u8.ToArray());
        }
    }

    [Test]
    public async Task AnUnassignedAdviserAnotherCustomerAndAnUnknownId_Are404()
    {
        var world = await WorldAsync();
        var otherAdviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Bea", "bea@north.example", "Password1!", world.Tenant.Id);
        var otherCustomer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Dee", "dee@north.example", "Password1!", world.Tenant.Id, otherAdviser.Id);
        var adviser = (await TestApp.IssueAccessTokenAsync(world.Adviser)).AccessToken;
        var unassigned = (await TestApp.IssueAccessTokenAsync(otherAdviser)).AccessToken;
        var customer = (await TestApp.IssueAccessTokenAsync(otherCustomer)).AccessToken;

        (await RequestAsync(unassigned, new { customerId = world.Customer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(customer, new { customerId = world.Customer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(adviser, new { customerId = otherCustomer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(world.Token, new { customerId = Guid.NewGuid() })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(world.Token, new { customerId = world.Adviser.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ASystemAdmin_Is403()
    {
        var world = await WorldAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        (await RequestAsync(system.AccessToken, new { customerId = world.Customer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsCustomerIs404_AndItsExecutionIsSeenByNoOne()
    {
        var north = await WorldAsync();
        var (southTenant, _, southCustomer, southTokens) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");
        await GrantAsync(southTenant.PublicId);
        var account = await CustomerPerformanceDb.OpenCustodialAsync(
            southTokens.AccessToken, southCustomer.PublicId, "NZD", CustomerPerformanceDb.Jul(1));
        await PerformanceDb.StoreAsync(account, CustomerPerformanceDb.Jul(1), CustomerPerformanceDb.Jul(5), 1_000.00m);
        var southExecution = await QueueAsync(southTokens.AccessToken, new { customerId = southCustomer.PublicId });
        var northTokens = new[]
        {
            north.Token,
            (await TestApp.IssueAccessTokenAsync(north.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(north.Customer)).AccessToken
        };

        foreach (var token in northTokens)
        {
            (await RequestAsync(token, new { customerId = southCustomer.PublicId })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await QueueAsync(north.Token, new { customerId = north.Customer.PublicId });
        foreach (var token in northTokens)
        {
            var list = await TenantHttp.Send(HttpMethod.Get, "/reports/executions?scope=Customer", token);
            list.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
            var ids = json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
            ids.Count.ShouldBe(1);
            ids.ShouldNotContain(southExecution);
            (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{southExecution}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{southExecution}/download", token)).StatusCode
                .ShouldBe(HttpStatusCode.NotFound);
        }
    }
}
