using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Reports.FeeIncome.FeeReportHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.FeeIncome;

/// <summary>Fee-income-report R23–R25: a request of the report by a TenantAdmin, by the platform's clock.</summary>
[Parallelizable]
public class RequestFeeIncomeReportTests : TestBase
{
    private static object LastMonth => Days(LastFinal.AddDays(-29), LastFinal);

    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    /// <summary>North with the report granted, an NZD advisory fee schedule from 1 January 2026 and an advisory fee run
    /// ended through the last final day.</summary>
    private static async Task<(int TenantId, string Admin, string Adviser, string Customer)> NorthAsync(
        bool granted = true, bool scheduled = true, bool accrued = true)
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        if (granted)
        {
            await PerformanceReportHttp.GrantAsync(tenant.PublicId, ReportId);
        }

        if (scheduled)
        {
            await InsertScheduleAsync(tenant.Id, "NZD", new DateOnly(2026, 1, 1), new FeeBand(0m, 1m));
        }

        if (accrued)
        {
            await EndedRunAsync(tenant.Id, LastFinal);
        }

        return (tenant.Id, tokens.AccessToken, (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken);
    }

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestAsync(null, LastMonth);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task ATenantAdmin_Queues_WithTheSnapshotOfTheTwoDays_AndNoAsOf()
    {
        var north = await NorthAsync();

        var executionId = await QueueAsync(north.Admin, new { to = Text(LastFinal), from = Text(LastFinal.AddDays(-29)) });

        var execution = await PerformanceReportHttp.ReadExecutionAsync(executionId);
        (execution.TriggerKind, execution.Status, execution.AsOf).ShouldBe(("Manual", "Queued", (DateTimeOffset?)null));
        execution.Parameters.ShouldBe($$"""{"from":"{{Text(LastFinal.AddDays(-29))}}","to":"{{Text(LastFinal)}}"}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Enqueued.ShouldBe([executionId]);
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403()
    {
        var north = await NorthAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        foreach (var token in new[] { north.Adviser, north.Customer, system.AccessToken })
        {
            (await RequestAsync(token, LastMonth)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task AReportNotGranted_Is404()
    {
        var north = await NorthAsync(granted: false);

        (await RequestAsync(north.Admin, LastMonth)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task EachBadParameter_Is400WithItsMessage()
    {
        var north = await NorthAsync();
        var from = LastFinal.AddDays(-29);

        (await ErrorsAsync(north.Admin, new { to = Text(LastFinal) })).ShouldBeError("from", "from is required.");
        (await ErrorsAsync(north.Admin, new { from = Text(from) })).ShouldBeError("to", "to is required.");
        (await ErrorsAsync(north.Admin, new { from = "1 April", to = Text(LastFinal) })).ShouldBeError("parameters", "parameters are not valid.");
        (await ErrorsAsync(north.Admin, new { from = Text(from), to = Text(LastFinal), customerId = Guid.NewGuid() }))
            .ShouldBeError("parameters", "unknown field.");
        (await ErrorsAsync(north.Admin, new { period = "LastMonth" })).ShouldBeError("period", "period is for a schedule.");
        (await ErrorsAsync(north.Admin, Days(from, LastFinal.AddDays(1))))
            .ShouldBeError("to", $"to must be on or before {Text(LastFinal)}, the last day whose prices are final.");
        (await ErrorsAsync(north.Admin, Days(LastFinal, LastFinal.AddDays(-1)))).ShouldBeError("from", "from must be on or before to.");
        (await ErrorsAsync(north.Admin, Days(LastFinal.AddDays(-366), LastFinal))).ShouldBeError("from", "A period covers at most 366 days.");
        (await QueueAsync(north.Admin, Days(LastFinal.AddDays(-365), LastFinal))).ShouldNotBe(Guid.Empty);
    }

    /// <summary>R25: with a schedule in effect by <c>to</c>, an ended Scheduled or Manual run through it is needed; a
    /// run that has not ended does not count.</summary>
    [Test]
    public async Task ARequestBeforeTheFirmIsAccruedThroughTo_Is400_AndAfterARun_Is202()
    {
        var north = await NorthAsync(accrued: false);
        var message = $"The advisory fee of the firm is not accrued through {Text(LastFinal)} yet.";

        (await ErrorsAsync(north.Admin, LastMonth)).ShouldBeError("to", message);

        await EndedRunAsync(north.TenantId, LastFinal, ended: false);
        await EndedRunAsync(north.TenantId, LastFinal.AddDays(-1), AdvisoryFeeRunTrigger.Manual);
        (await ErrorsAsync(north.Admin, LastMonth)).ShouldBeError("to", message);
        (await QueueAsync(north.Admin, Days(LastFinal.AddDays(-30), LastFinal.AddDays(-1)))).ShouldNotBe(Guid.Empty);

        await EndedRunAsync(north.TenantId, LastFinal, AdvisoryFeeRunTrigger.Manual);
        (await QueueAsync(north.Admin, LastMonth)).ShouldNotBe(Guid.Empty);
    }

    /// <summary>R25: a Tenant with no advisory fee schedule in effect by <c>to</c> is not checked.</summary>
    [Test]
    public async Task ATenantWithNoScheduleInEffect_IsNotChecked()
    {
        var north = await NorthAsync(scheduled: false, accrued: false);

        (await QueueAsync(north.Admin, LastMonth)).ShouldNotBe(Guid.Empty);

        await InsertScheduleAsync(north.TenantId, "USD", LastFinal.AddDays(1), new FeeBand(0m, 1m));
        (await QueueAsync(north.Admin, LastMonth)).ShouldNotBe(Guid.Empty);
    }

    [Test]
    public async Task ATenantAdminOfAnotherTenant_DoesNotSeeTheExecution()
    {
        var north = await NorthAsync();
        var executionId = await QueueAsync(north.Admin, LastMonth);
        var (_, _, _, south) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "tess@south.example", adviserEmail: "ann@south.example", customerEmail: "ned@south.example");

        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", south.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(HttpMethod.Get, $"/reports/executions/{executionId}", north.Admin)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
