using System.Globalization;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Valuations;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R1, R4–R6, R14: <c>POST /reports/batches</c>. The days are read from the platform's clock.</summary>
[Parallelizable]
public class RequestReportBatchTests : TestBase
{
    private static DateOnly LastFinal => ValuationRules.LastFinalDay(ValuationHttp.Today);

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static object Days(DateOnly from, DateOnly to) => new { from = Text(from), to = Text(to) };

    private static object Quarter => Days(LastFinal.AddDays(-89), LastFinal);

    [SetUp]
    public void ClearScheduler() =>
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().Clear();

    /// <summary>North with the statement granted and valued through the last final day.</summary>
    private static async Task<(int TenantId, string Admin, string Adviser, string Customer)> NorthAsync(bool valued = true)
    {
        var (tenant, adviser, customer, tokens) = await AccountHttp.SignInTenantAdmin();
        await GrantAsync(tenant.PublicId, StatementId);
        if (valued)
        {
            await ValuationRunDb.RunAsync(tenant.Id, LastFinal);
        }

        return (tenant.Id, tokens.AccessToken, (await TestApp.IssueAccessTokenAsync(adviser)).AccessToken,
            (await TestApp.IssueAccessTokenAsync(customer)).AccessToken);
    }

    [Test]
    public async Task WithoutBearer_Is401WithoutRedirect()
    {
        var response = await RequestBatchAsync(null, StatementId, Quarter);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [Test]
    public async Task AnAdviserACustomerAndASystemAdmin_Are403()
    {
        var north = await NorthAsync();
        var system = await TenantHttp.SignInSystemAdmin();

        foreach (var token in new[] { north.Adviser, north.Customer, system.AccessToken })
        {
            (await RequestBatchAsync(token, StatementId, Quarter)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    // R3, R5: the batch is stored with its snapshot, Manual, the TenantAdmin, not started; its job is queued.
    [Test]
    public async Task ABatch_Is202_IsStored_AndItsJobIsQueued()
    {
        var north = await NorthAsync();

        var batchId = await QueueBatchAsync(north.Admin, StatementId, new { to = Text(LastFinal), from = Text(LastFinal.AddDays(-89)) });

        var batch = await ReadBatchAsync(batchId);
        (batch.TenantId, batch.TriggerKind, batch.ScheduleId, batch.StartedAt, batch.StartFailedAt)
            .ShouldBe((north.TenantId, "Manual", (int?)null, (DateTimeOffset?)null, (DateTimeOffset?)null));
        batch.TriggeredByUserId.ShouldBe(await PersonIdAsync("tess@north.example"));
        batch.ParametersJson.ShouldBe($$"""{"from":"{{Text(LastFinal.AddDays(-89))}}","to":"{{Text(LastFinal)}}"}""");
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().EnqueuedBatches.ShouldBe([batchId]);
    }

    // R14: a second batch of the same report and period is a new batch.
    [Test]
    public async Task ASecondBatchOfTheSamePeriod_IsANewBatch()
    {
        var north = await NorthAsync();

        var first = await QueueBatchAsync(north.Admin, StatementId, Quarter);
        var second = await QueueBatchAsync(north.Admin, StatementId, Quarter);

        second.ShouldNotBe(first);
    }

    [Test]
    public async Task EachBadParameter_Is400WithItsMessage()
    {
        var north = await NorthAsync();
        var from = LastFinal.AddDays(-89);

        async Task ShouldRefuse(object parameters, string key, string message)
        {
            var errors = await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(north.Admin, StatementId, parameters));
            errors.Keys.ShouldBe([key]);
            errors[key].ShouldBe([message]);
        }

        await ShouldRefuse(new { to = Text(LastFinal) }, "from", "from is required.");
        await ShouldRefuse(new { from = Text(from) }, "to", "to is required.");
        await ShouldRefuse(new { customerId = Guid.NewGuid(), from = Text(from), to = Text(LastFinal) }, "customerId", "A batch names no customer.");
        await ShouldRefuse(new { period = "LastQuarter", from = Text(from), to = Text(LastFinal) }, "period", "period is for a schedule.");
        await ShouldRefuse(new { from = Text(from), to = Text(LastFinal), asOf = Text(LastFinal) }, "parameters", "unknown field.");
        await ShouldRefuse(new { from = Text(from), to = 20261231 }, "parameters", "parameters are not valid.");
        await ShouldRefuse(Days(from, LastFinal.AddDays(1)), "to",
            $"to must be on or before {Text(LastFinal)}, the last day whose prices are final.");
        await ShouldRefuse(Days(LastFinal.AddDays(1), LastFinal.AddDays(1)), "to",
            $"to must be on or before {Text(LastFinal)}, the last day whose prices are final.");
        await ShouldRefuse(Days(LastFinal, LastFinal.AddDays(-1)), "from", "from must be on or before to.");
        await ShouldRefuse(Days(LastFinal.AddDays(-3660), LastFinal), "from", "A period covers at most 3,660 days.");

        var notAnObject = await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(north.Admin, StatementId, new[] { 1 }));
        notAnObject.Keys.ShouldBe(["parameters"]);
        FunctionalTestSetup.WebApiServices.GetRequiredService<RecordingReportScheduler>().EnqueuedBatches.ShouldBeEmpty();
    }

    // R6: no ended valuation run of the Tenant through to.
    [Test]
    public async Task ABatchBeforeTheFirmIsValuedThroughTo_Is400_AndAfterARun_Is202()
    {
        var north = await NorthAsync(valued: false);

        var none = await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(north.Admin, StatementId, Quarter));
        none["to"].ShouldBe([$"The accounts of the firm are not valued through {Text(LastFinal)} yet."]);

        await ValuationRunDb.RunAsync(north.TenantId, LastFinal.AddDays(-1));
        var dayBefore = await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(north.Admin, StatementId, Quarter));
        dayBefore["to"].ShouldBe([$"The accounts of the firm are not valued through {Text(LastFinal)} yet."]);
        (await QueueBatchAsync(north.Admin, StatementId, Days(LastFinal.AddDays(-30), LastFinal.AddDays(-1)))).ShouldNotBe(Guid.Empty);

        await ValuationRunDb.RunAsync(north.TenantId, LastFinal);
        (await QueueBatchAsync(north.Admin, StatementId, Quarter)).ShouldNotBe(Guid.Empty);
    }

    // R4: a report with no batch side, not granted, not active, without manual, or unknown.
    [Test]
    public async Task AReportThatTakesNoBatchOrIsNotAvailable_Is404()
    {
        var (tenant, _, _, tokens) = await AccountHttp.SignInTenantAdmin();
        await ValuationRunDb.RunAsync(tenant.Id, LastFinal);
        await GrantAsync(tenant.PublicId, TransactionsId);

        (await RequestBatchAsync(tokens.AccessToken, TransactionsId, Quarter)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestBatchAsync(tokens.AccessToken, StatementId, Quarter)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestBatchAsync(tokens.AccessToken, Guid.NewGuid(), Quarter)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await GrantAsync(tenant.PublicId, StatementId);
        await SetCatalogAsync(StatementId, active: false);
        (await RequestBatchAsync(tokens.AccessToken, StatementId, Quarter)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await SetCatalogAsync(StatementId, active: true, triggers: """["scheduled"]""");
        (await RequestBatchAsync(tokens.AccessToken, StatementId, Quarter)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await SetCatalogAsync(StatementId, active: true);
        (await QueueBatchAsync(tokens.AccessToken, StatementId, Quarter)).ShouldNotBe(Guid.Empty);
    }
}
