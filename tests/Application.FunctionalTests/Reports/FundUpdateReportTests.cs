using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>Asks for a Fund Update and runs it on the first Monday after the quarter of docs/features/fund-update.md §1.1, 28 years
/// early.</summary>
internal static class FundUpdateReportHttp
{
    public static readonly Guid ReportId = Guid.Parse("88c655a2-9dd1-4655-9a86-0b0bd8e8470c");

    public static readonly DateTimeOffset RunAt = new(2000, 4, 3, 2, 40, 0, TimeSpan.Zero);

    public static Task GrantAsync(FundUpdateWorld world) => BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ReportId);

    public static Task<HttpResponseMessage> RequestAsync(string? token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ReportId, parameters });

    /// <summary>The id of an execution that waits for the <c>worker</c>.</summary>
    public static async Task<Guid> QueueAsync(FundUpdateWorld world, string quarterEnd = "2000-03-31") =>
        (await FundHttp.JsonAsync(await RequestAsync(world.Admin, new { managedFundId = world.FundId, quarterEnd }), HttpStatusCode.Accepted))
        .GetProperty("id").GetGuid();

    /// <summary>The id of an execution that succeeded.</summary>
    public static async Task<Guid> PrintAsync(FundUpdateWorld world, string quarterEnd = "2000-03-31")
    {
        var execution = await QueueAsync(world, quarterEnd);
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.TriggerKind, row.Status, row.ErrorMessage, row.AsOf).ShouldBe(("Manual", "Succeeded", null, null));
        return execution;
    }
}

/// <summary>Fund-update R31 to R39 (docs/features/fund-update.md): the Fund Update, asked for by a TenantAdmin and made by the
/// <c>worker</c>.</summary>
[Parallelizable]
public class FundUpdateReportTests : TestBase
{
    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await FundUpdateReportHttp.RequestAsync(token, parameters))).ShouldBeError(field, message);

    /// <summary>§1.1 in a document: the figures of the read, the texts of the settings and nobody who holds units.</summary>
    [Test]
    public async Task TheUpdateOfTheExample_IsPrinted()
    {
        var world = await FundUpdateWorld.WithFiguresAsync();
        await FundUpdateHttp.AddMixAsync(world.Admin, world.FundId);
        await FundUpdateHttp.PutSettingsAsync(world.Admin, world.FundId, FundUpdateHttp.SettingsBody());
        await FundUpdateReportHttp.GrantAsync(world);

        var execution = await FundUpdateReportHttp.PrintAsync(world);

        (await PerformanceReportHttp.ReadExecutionAsync(execution)).Parameters
            .ShouldBe($$"""{"managedFundId":"{{world.FundId}}","quarterEnd":"2000-03-31"}""");
        var text = await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
        foreach (var words in new[]
                 {
                     "Fund Update", "North Advisory", "North Balanced Fund (NBF)", "Scheme: Demo Wealth Investment Funds", "For the quarter ended 31 March 2000",
                     "Made on 3 April 2000 (UTC)", "What is the purpose of this update?", "Description of this fund", "Total value of the fund 838,687 NZD",
                     "The date the fund started 1 February 1999", "What are the risks of investing?", "returns data for the 60 weeks to 31 March 2000",
                     "How has the fund performed?", "Annual return (after deductions for charges and tax) 3.18%",
                     "Annual return (after deductions for charges but before tax) 3.30%", "+4.06%", "What fees are investors charged?", "Total fund charges 1.75%",
                     "Example of how this applies to an investor", "330.05 NZD", "317.90 NZD", "What does the fund invest in?", "Australasian equities 47.14%",
                     "Koru Holdings Australasian equities NZ 47.22%", "Newco Unknown Not stated 1.98%", "Key personnel", "Further information", "Notes",
                     "from 29 December 1999", "Newco."
                 })
        {
            text.ShouldContain(words);
        }

        foreach (var hidden in new[] { "Tess", "Financial Markets Conduct Act", "Not worked out" })
        {
            text.ShouldNotContain(hidden);
        }
    }

    /// <summary>R16, R32: each refusal of a request, with its words.</summary>
    [Test]
    public async Task ARequest_IsRefused_ForWhatCannotBePrinted()
    {
        var world = await FundUpdateWorld.CreateAsync();
        var valid = new { managedFundId = world.FundId, quarterEnd = "2000-03-31" };
        (await FundUpdateReportHttp.RequestAsync(world.Admin, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await FundUpdateReportHttp.GrantAsync(world);
        var future = $"{DateTime.UtcNow.Year + 1}-12-31";

        object For(object? quarterEnd) => new { managedFundId = world.FundId, quarterEnd };
        foreach (var (parameters, field, message) in new (object, string, string)[]
                 {
                     (new { quarterEnd = "2000-03-31" }, "managedFundId", "managedFundId is required."),
                     (new { managedFundId = world.FundId }, "quarterEnd", "quarterEnd is required."),
                     (new { managedFundId = Guid.NewGuid(), quarterEnd = "2000-03-31" }, "managedFundId", "The managed fund was not found."),
                     (For("31 March 2000"), "quarterEnd", "quarterEnd must be a date (yyyy-MM-dd)."),
                     (For("2000-03-30"), "quarterEnd", "quarterEnd must be 31 March, 30 June, 30 September or 31 December."),
                     (For(future), "quarterEnd", $"The quarter to {future} has not ended."),
                     (For("1998-12-31"), "quarterEnd", "North Balanced Fund has no unit price on or before 1998-12-31."),
                     (For("2000-06-30"), "quarterEnd", "The dealing of North Balanced Fund is not done through 2000-06-30 yet."),
                     (For(20000331), "parameters", "parameters are not valid."),
                     (new { managedFundId = world.FundId, quarterEnd = "2000-03-31", taxYear = 2000 }, "parameters", "unknown field.")
                 })
        {
            await ShouldRefuseAsync(world.Admin, parameters, field, message);
        }

        await world.SetThroughAsync(FundUpdateWorld.QuarterEnd, attributed: new DateOnly(2000, 3, 30));
        await ShouldRefuseAsync(world.Admin, valid, "quarterEnd", "The income of North Balanced Fund is not attributed through 2000-03-31 yet.");
    }

    /// <summary>R31: who may ask, and that nothing else asks for it.</summary>
    [Test]
    public async Task OnlyAPersonOfTheFirm_AsksForIt()
    {
        var world = await FundUpdateWorld.CreateAsync();
        await FundUpdateReportHttp.GrantAsync(world);
        var valid = new { managedFundId = world.FundId, quarterEnd = "2000-03-31" };

        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer, world.Fund.System })
        {
            (await FundUpdateReportHttp.RequestAsync(token, valid)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        await BatchHttp.GrantAsync(south.Tenant.PublicId, FundUpdateReportHttp.ReportId);
        await ShouldRefuseAsync(south.Admin, valid, "managedFundId", "The managed fund was not found.");
        await ShouldRefuseAsync(south.Admin, new { managedFundId = south.FundId, quarterEnd = "2000-03-31" }, "quarterEnd",
            "North Balanced Fund has no unit price on or before 2000-03-31.");

        await BatchHttp.SetCatalogAsync(FundUpdateReportHttp.ReportId, active: true);
        (await TenantHttp.Send(
                HttpMethod.Post, "/reports/schedules", world.Admin,
                new { reportId = FundUpdateReportHttp.ReportId, parameters = valid, cron = "0 8 1 * *", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await BatchHttp.RequestBatchAsync(world.Admin, FundUpdateReportHttp.ReportId, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R33: a quarter end that stopped being ready between the request and the run is refused, and no file is written.</summary>
    [Test]
    public async Task AQuarterEndThatIsNotReadyAnyMore_FailsTheExecution()
    {
        var world = await FundUpdateWorld.CreateAsync();
        await FundUpdateReportHttp.GrantAsync(world);
        var execution = await FundUpdateReportHttp.QueueAsync(world);
        await world.SetThroughAsync(FundUpdateWorld.QuarterEnd, dealt: new DateOnly(2000, 3, 30));

        await FixedClockReportJob.ExecuteAsync(execution, FundUpdateReportHttp.RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.Status, row.ErrorMessage, row.ResultKey, await PerformanceReportHttp.ReadFailureKindAsync(execution))
            .ShouldBe(("Failed", "The dealing of North Balanced Fund is not done through 2000-03-31 yet.", null, "Refused"));
    }
}
