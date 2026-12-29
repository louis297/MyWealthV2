using System.Net;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>Fund-limits R26 to R30 (docs/features/fund-limits.md): the Limit Breach Report, asked for by a TenantAdmin and made by the
/// <c>worker</c>, on the week of §1.1, five years early. No run of a test checks a whole quarter, so the last checked day is moved to its
/// end.</summary>
[Parallelizable]
public class LimitBreachReportTests : TestBase
{
    private const string Quarter = "2023-06-30";
    private static readonly Guid ReportId = Guid.Parse("8b8fc6ad-83fc-4dd0-a8b5-09843d9045db");
    private static readonly DateOnly QuarterEnd = new(2023, 6, 30);
    private static readonly DateTimeOffset RunAt = new(2023, 7, 3, 2, 40, 0, TimeSpan.Zero);

    private static Task<HttpResponseMessage> RequestAsync(string? token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ReportId, parameters });

    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await RequestAsync(token, parameters))).ShouldBeError(field, message);

    private static Task CheckedThroughAsync(Guid fundId, DateOnly? day) => FundIncomeDb.InDbAsync(db => db.ManagedFunds.IgnoreQueryFilters()
        .Where(row => row.PublicId == fundId).ExecuteUpdateAsync(row => row.SetProperty(item => item.LimitsCheckedThrough, day)));

    /// <summary>The breach of the example, ended and assessed as material, in a quarter that is checked.</summary>
    private static async Task<FundLimitWorld> CreateAsync()
    {
        var world = await FundLimitWorld.CreateAsync();
        await world.RunAsync(FundLimitWorld.Thursday);
        await world.SellAsync();
        await world.RunAsync(FundLimitWorld.NextFriday);
        await CheckedThroughAsync(world.FundId, QuarterEnd);
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ReportId);
        return world;
    }

    private static async Task<Guid> SharesAsync(FundLimitWorld world) =>
        (await FundLimitDb.BreachesAsync(world.FundId)).Single(row => row.Category == AssetCategory.AustralasianEquities).PublicId;

    private static async Task<Guid> QueueAsync(FundLimitWorld world) =>
        (await FundHttp.JsonAsync(await RequestAsync(world.Admin, new { managedFundId = world.FundId, quarterEnd = Quarter }), HttpStatusCode.Accepted))
        .GetProperty("id").GetGuid();

    private static async Task<string> PrintAsync(FundLimitWorld world)
    {
        var execution = await QueueAsync(world);
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.TriggerKind, row.Status, row.ErrorMessage, row.Parameters)
            .ShouldBe(("Manual", "Succeeded", null, $$"""{"managedFundId":"{{world.FundId}}","quarterEnd":"{{Quarter}}"}"""));
        return await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
    }

    /// <summary>§1.1 in a document, before and after the firm assessed the breach. A breach of a requirement of a PIE is in none, and
    /// nobody who holds units.</summary>
    [Test]
    public async Task TheBreachOfTheExample_IsPrinted()
    {
        var world = await CreateAsync();
        var before = await PrintAsync(world);
        before.ShouldContain("assessed no breach of a limit of the investment policy of North Balanced Fund");
        before.ShouldContain("Not assessed");

        await FundLimitHttp.AssessAsync(world.Admin, world.FundId, await SharesAsync(world), FundLimitWorld.Wednesday);
        var text = await PrintAsync(world);

        foreach (var words in new[]
                 {
                     "Limit Breach Report", "North Advisory", "North Balanced Fund (NBF)", "Scheme: Not stated", "For the quarter ended 30 June 2023",
                     "Made on 3 July 2023 (UTC)", "assessed 1 breach of a limit", "10 May 2023", "50.19% of the assets on 8 May 2023",
                     "KORU rose by 3.5% in four days.", "Scheme as a whole: not held", "8 May 2023; continued for 4 days, to 11 May 2023",
                     "2,000 KORU shares were sold on 12 May.", "None", "What a portfolio investment entity (PIE) must meet is not part of it."
                 })
        {
            text.ShouldContain(words);
        }

        foreach (var hidden in new[] { world.Fund.People.Customer.Name, world.Fund.People.OtherCustomer.Name, "Tess", "56.9", "Not assessed", "could not be checked" })
        {
            text.ShouldNotContain(hidden);
        }
    }

    /// <summary>R27: each refusal of a request, with its words.</summary>
    [Test]
    public async Task ARequest_IsRefused_ForWhatCannotBePrinted()
    {
        var world = await FundLimitWorld.CreateAsync();
        var valid = new { managedFundId = world.FundId, quarterEnd = Quarter };
        (await RequestAsync(world.Admin, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ReportId);
        var future = $"{DateTime.UtcNow.Year + 1}-12-31";
        const string notChecked = "The limits of North Balanced Fund are not checked through 2023-06-30 yet.";

        object For(object? quarterEnd) => new { managedFundId = world.FundId, quarterEnd };
        foreach (var (parameters, field, message) in new (object, string, string)[]
                 {
                     (new { quarterEnd = Quarter }, "managedFundId", "managedFundId is required."),
                     (new { managedFundId = world.FundId }, "quarterEnd", "quarterEnd is required."),
                     (new { managedFundId = Guid.NewGuid(), quarterEnd = Quarter }, "managedFundId", "The managed fund was not found."),
                     (For("30 June 2023"), "quarterEnd", "quarterEnd must be a date (yyyy-MM-dd)."),
                     (For("2023-06-29"), "quarterEnd", "quarterEnd must be 31 March, 30 June, 30 September or 31 December."),
                     (For(future), "quarterEnd", $"The quarter to {future} has not ended."),
                     (For("2023-03-31"), "quarterEnd", "North Balanced Fund did not exist on 2023-03-31."), (valid, "quarterEnd", notChecked),
                     (new { managedFundId = world.FundId, quarterEnd = Quarter, taxYear = 2023 }, "parameters", "unknown field.")
                 })
        {
            await ShouldRefuseAsync(world.Admin, parameters, field, message);
        }

        await CheckedThroughAsync(world.FundId, QuarterEnd.AddDays(-1));
        await ShouldRefuseAsync(world.Admin, valid, "quarterEnd", notChecked);
        await CheckedThroughAsync(world.FundId, QuarterEnd);
        (await RequestAsync(world.Admin, valid)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    /// <summary>R26: who may ask, and that nothing else asks for it.</summary>
    [Test]
    public async Task OnlyATenantAdmin_AsksForIt()
    {
        var world = await CreateAsync();
        var valid = new { managedFundId = world.FundId, quarterEnd = Quarter };

        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer, world.Fund.System, world.Fund.Officer })
        {
            (await RequestAsync(token, valid)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        await BatchHttp.GrantAsync(south.Tenant.PublicId, ReportId);
        await ShouldRefuseAsync(south.Admin, valid, "managedFundId", "The managed fund was not found.");

        (await TenantHttp.Send(
                HttpMethod.Post, "/reports/schedules", world.Admin, new { reportId = ReportId, parameters = valid, cron = "0 8 1 * *", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await BatchHttp.RequestBatchAsync(world.Admin, ReportId, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R28: a quarter that is not checked any more when the <c>worker</c> comes to it is refused, and no file is written.</summary>
    [Test]
    public async Task AQuarterThatIsNotChecked_FailsTheExecution()
    {
        var world = await CreateAsync();
        var execution = await QueueAsync(world);
        await CheckedThroughAsync(world.FundId, QuarterEnd.AddDays(-1));

        await FixedClockReportJob.ExecuteAsync(execution, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.Status, row.ErrorMessage, row.ResultKey, await PerformanceReportHttp.ReadFailureKindAsync(execution))
            .ShouldBe(("Failed", "The limits of North Balanced Fund are not checked through 2023-06-30 yet.", null, "Refused"));
    }
}
