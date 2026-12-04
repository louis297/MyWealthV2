using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>
/// names-not-ids S3: a report run and a report schedule carry the name of their report, whether or not the report is
/// still active or granted to the firm.
/// </summary>
[Parallelizable]
public class ReportNameTests : TestBase
{
    private const string Name = "Customer Transactions Report";
    private static readonly Guid CustomerTransactionsId = Guid.Parse("8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11");

    [Test]
    public async Task ARunAndASchedule_OfAGrantedReport_CarryItsName()
    {
        var world = await WorldAsync();

        using (var list = await ReadAsync(world.Token, "/reports/executions?scope=Customer"))
        {
            var run = list.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
            run.GetProperty("reportId").GetGuid().ShouldBe(CustomerTransactionsId);
            run.GetProperty("reportName").GetString().ShouldBe(Name);
        }

        using (var run = await ReadAsync(world.Token, $"/reports/executions/{world.ExecutionId}"))
        {
            run.RootElement.GetProperty("reportName").GetString().ShouldBe(Name);
        }

        using var schedules = await ReadAsync(world.Token, "/reports/schedules?scope=Customer");
        var schedule = schedules.RootElement.EnumerateArray().ShouldHaveSingleItem();
        schedule.GetProperty("reportId").GetGuid().ShouldBe(CustomerTransactionsId);
        schedule.GetProperty("reportName").GetString().ShouldBe(Name);
    }

    [Test]
    public async Task TheGrantRevoked_TheRunsKeepTheNameOfTheReport()
    {
        var world = await WorldAsync();
        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(
                HttpMethod.Delete, $"/tenants/{world.Tenant.PublicId}/reports/{CustomerTransactionsId}", system.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await AssertRunsNamedAndCatalogWithoutAsync(world);
    }

    [Test]
    public async Task TheReportMadeInactive_TheRunsKeepTheNameOfTheReport()
    {
        var world = await WorldAsync();
        var system = await TenantHttp.SignInSystemAdmin();
        try
        {
            (await TenantHttp.Send(
                    HttpMethod.Put, $"/reports/{CustomerTransactionsId}", system.AccessToken, new { isActive = false }))
                .StatusCode.ShouldBe(HttpStatusCode.NoContent);

            await AssertRunsNamedAndCatalogWithoutAsync(world);
        }
        finally
        {
            using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Reports] SET [IsActive] = {true} WHERE [PublicId] = {CustomerTransactionsId}");
        }
    }

    private static async Task AssertRunsNamedAndCatalogWithoutAsync(World world)
    {
        using (var list = await ReadAsync(world.Token, "/reports/executions?scope=Customer"))
        {
            var run = list.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
            run.GetProperty("reportName").GetString().ShouldBe(Name);
        }

        using var catalog = await ReadAsync(world.Token, "/reports?scope=Customer");
        catalog.RootElement.EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ShouldNotContain(CustomerTransactionsId);
    }

    private sealed record World(Tenant Tenant, string Token, Guid ExecutionId);

    /// <summary>A firm granted the Customer Transactions Report, with a run and a schedule of it for Ned North.</summary>
    private static async Task<World> WorldAsync()
    {
        var (tenant, _, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        var system = await TenantHttp.SignInSystemAdmin();
        (await TenantHttp.Send(
                HttpMethod.Post, $"/tenants/{tenant.PublicId}/reports", system.AccessToken,
                new { reportId = CustomerTransactionsId }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var parameters = JsonSerializer.Serialize(new
        {
            customerId = customer.PublicId,
            from = "2026-01-01",
            to = "2026-03-31",
            includeClosedAccounts = false
        });
        var executionId = Guid.NewGuid();
        var scheduleId = Guid.NewGuid();
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $$"""
                INSERT INTO [ReportExecutions]
                    ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
                SELECT {{executionId}}, [Id], {{tenant.Id}}, N'Manual', N'Succeeded', {{parameters}}, SYSDATETIMEOFFSET(), N'test'
                FROM [Reports]
                WHERE [PublicId] = {{CustomerTransactionsId}}
                """);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $$"""
                INSERT INTO [ReportSchedules]
                    ([PublicId], [ReportId], [TenantId], [ParametersJson], [IsActive], [Cron], [Created], [CreatedBy])
                SELECT {{scheduleId}}, [Id], {{tenant.Id}}, {{parameters}}, 1, N'0 9 1 * *', SYSDATETIMEOFFSET(), N'test'
                FROM [Reports]
                WHERE [PublicId] = {{CustomerTransactionsId}}
                """);
        }

        return new World(tenant, tokens.AccessToken, executionId);
    }

    private static async Task<JsonDocument> ReadAsync(string token, string path)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, path, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
