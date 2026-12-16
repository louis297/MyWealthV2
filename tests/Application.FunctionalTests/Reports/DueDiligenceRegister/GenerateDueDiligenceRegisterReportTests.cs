using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Users;
using static MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister.RegisterReportHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.FundsUnderManagement.GenerateFundsUnderManagementReportTests;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R39, R42, R43: the generation of the Due Diligence Register.</summary>
[Parallelizable]
public class GenerateDueDiligenceRegisterReportTests : TestBase
{
    private static async Task<string> PdfTextAsync(Guid tenantId, Guid executionId)
    {
        var pdf = await ReadFileAsync(tenantId, executionId);
        pdf.ShouldNotBeEmpty();
        return Text(pdf);
    }

    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    [Test]
    public async Task ARegister_Succeeds_PrintsEveryCustomerAndTheYear_AndIsDownloadedByASecondTenantAdmin()
    {
        var world = await WorldAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await RelationshipFixture.EndAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var now = DateTimeOffset.UtcNow;
        var executionId = await QueueAsync(world.TenantAdmin.AccessToken, new { });

        await FixedClockReportJob.ExecuteAsync(executionId, now);

        var row = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (row.Status, row.ErrorMessage).ShouldBe(("Succeeded", null));
        var text = await PdfTextAsync(world.Tenant.PublicId, executionId);
        text.ShouldContain("Due Diligence Register");
        text.ShouldContain("Tenant: North Advisory");
        var yesterday = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);
        text.ShouldContain($"Year counted: {yesterday.AddYears(-1).AddDays(1):yyyy-MM-dd} to {yesterday:yyyy-MM-dd}");
        text.ShouldContain(world.Customer.Name);
        text.ShouldContain("Olga Other");
        text.ShouldContain("Standard, Low");
        text.ShouldContain("(Low)");
        text.ShouldContain($"Ended {DateTime.UtcNow:yyyy-MM-dd}.");

        var download = await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}/download", world.SecondTenantAdmin.AccessToken);
        download.StatusCode.ShouldBe(HttpStatusCode.OK);
        download.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
    }

    [Test]
    public async Task ARegisterWithTo_CountsTheYearToThatDay()
    {
        var world = await WorldAsync();
        var executionId = await QueueAsync(world.TenantAdmin.AccessToken, new { to = "2026-06-30" });

        await FixedClockReportJob.ExecuteAsync(executionId, DateTimeOffset.UtcNow);

        (await PdfTextAsync(world.Tenant.PublicId, executionId)).ShouldContain("Year counted: 2025-07-01 to 2026-06-30");
    }

    [Test]
    public async Task ATenantWithNoCustomer_GetsARegisterThatSaysSo()
    {
        var tenant = await TestApp.CreateTenantAsync("Empty Advisory", "empty-advisory");
        await TestApp.CreatePersonAsync(Domain.Enums.UserRole.TenantAdmin, "Tess Admin", "tess@empty.example", "Password1!", tenant.Id);
        await PerformanceReportHttp.GrantAsync(tenant.PublicId, ReportId);
        var token = (await FunctionalTestSetup.Oidc.SignInAsync("tess@empty.example", "Password1!", "empty-advisory")).AccessToken;
        var executionId = await QueueAsync(token, new { });

        await FixedClockReportJob.ExecuteAsync(executionId, DateTimeOffset.UtcNow);

        (await PerformanceReportHttp.ReadExecutionAsync(executionId)).Status.ShouldBe("Succeeded");
        (await PdfTextAsync(tenant.PublicId, executionId)).ShouldContain("None.");
    }
}
