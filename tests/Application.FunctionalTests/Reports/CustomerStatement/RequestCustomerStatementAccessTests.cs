using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement.StatementHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.CustomerStatement;

/// <summary>Customer-statement R2: who may request the statement and see its execution, and the two-tenant isolation of
/// the Customer and of the executions.</summary>
[Parallelizable]
public class RequestCustomerStatementAccessTests : TestBase
{
    private static object Quarter(Guid customerId) => new { customerId, from = "2026-06-15", to = "2026-07-05" };

    private static async Task<CustomerPerformanceWorld> WorldAsync()
    {
        var world = await CustomerPerformanceWorld.CreateAsync();
        await GrantAsync(world.Tenant.PublicId);
        return world;
    }

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestAsync(null, Quarter(Guid.NewGuid()));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task TheTenantAdminTheAssignedAdviserAndTheCustomer_RequestTheStatementAndSeeItsExecution()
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
            var executionId = await QueueAsync(token, Quarter(world.Customer.PublicId));

            var execution = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", token);
            execution.StatusCode.ShouldBe(HttpStatusCode.OK, await execution.Content.ReadAsStringAsync());
            using var json = JsonDocument.Parse(await execution.Content.ReadAsStringAsync());
            json.RootElement.GetProperty("parameters").GetProperty("from").GetString().ShouldBe("2026-06-15");
        }
    }

    [Test]
    public async Task TheTenantAdminTheAssignedAdviserAndTheCustomer_DownloadTheSamePdf()
    {
        var world = await StatementWorld.CreateAsync();
        var tokens = new[]
        {
            world.Token,
            (await TestApp.IssueAccessTokenAsync(world.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(world.Customer)).AccessToken
        };
        var executionId = await QueueAsync((await TestApp.IssueAccessTokenAsync(world.Customer)).AccessToken, Quarter(world.Customer.PublicId));
        await FixedClockReportJob.ExecuteAsync(executionId, new DateTimeOffset(2026, 12, 8, 1, 15, 0, TimeSpan.Zero));

        foreach (var token in tokens)
        {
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

        (await RequestAsync(unassigned, Quarter(world.Customer.PublicId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(customer, Quarter(world.Customer.PublicId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(adviser, Quarter(otherCustomer.PublicId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(world.Token, Quarter(Guid.NewGuid()))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestAsync(world.Token, Quarter(world.Adviser.PublicId))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ASystemAdmin_Is403()
    {
        var world = await WorldAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        (await RequestAsync(system.AccessToken, Quarter(world.Customer.PublicId))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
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
        var southExecution = await QueueAsync(southTokens.AccessToken, new { customerId = southCustomer.PublicId, from = "2026-07-01", to = "2026-07-05" });
        var northTokens = new[]
        {
            north.Token,
            (await TestApp.IssueAccessTokenAsync(north.Adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(north.Customer)).AccessToken
        };

        foreach (var token in northTokens)
        {
            (await RequestAsync(token, new { customerId = southCustomer.PublicId, from = "2026-07-01", to = "2026-07-05" }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await QueueAsync(north.Token, Quarter(north.Customer.PublicId));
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
