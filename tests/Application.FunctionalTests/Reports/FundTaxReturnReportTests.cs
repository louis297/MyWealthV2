using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>Fund-tax-statements R40 and R41 (docs/features/fund-tax-statements.md): the Fund Tax Return Report, asked for by a TenantAdmin
/// while the year is not final and again when it is.</summary>
[Parallelizable]
public class FundTaxReturnReportTests : TestBase
{
    private static readonly Guid ReturnReportId = Guid.Parse("51870a5a-dcb7-4361-aa6b-96f56bca8c9b");
    private static readonly DateTimeOffset RunAt = new(2022, 5, 10, 1, 30, 0, TimeSpan.Zero);

    private static Task<HttpResponseMessage> RequestAsync(string? token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = ReturnReportId, parameters });

    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await RequestAsync(token, parameters))).ShouldBeError(field, message);

    private static async Task<string> PrintAsync(FundTaxWorld world)
    {
        var response = await RequestAsync(world.Admin, new { managedFundId = world.FundId, taxYear = 2022 });
        var execution = (await FundHttp.JsonAsync(response, HttpStatusCode.Accepted)).GetProperty("id").GetGuid();
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.TriggerKind, row.Status, row.ErrorMessage, row.AsOf).ShouldBe(("Manual", "Succeeded", null, null));
        row.Parameters.ShouldBe($$"""{"managedFundId":"{{world.FundId}}","taxYear":2022}""");
        return await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
    }

    [Test]
    public async Task TheReport_IsMadeOfTheYearAsItIs()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        var valid = new { managedFundId = world.FundId, taxYear = 2022 };
        (await RequestAsync(world.Admin, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ReturnReportId);

        await ShouldRefuseAsync(world.Admin, valid, "taxYear", "No quarter of tax year 2022 is applied for this fund.");
        await ShouldRefuseAsync(world.Admin, new { taxYear = 2022 }, "managedFundId", "managedFundId is required.");
        await ShouldRefuseAsync(world.Admin, new { managedFundId = world.FundId }, "taxYear", "taxYear is required.");
        await ShouldRefuseAsync(world.Admin, new { managedFundId = Guid.NewGuid(), taxYear = 2022 }, "managedFundId", "The managed fund was not found.");
        await ShouldRefuseAsync(world.Admin, new { managedFundId = world.FundId, taxYear = 2022, quarter = 3 }, "parameters", "unknown field.");
        await ShouldRefuseAsync(world.Admin, new { managedFundId = world.FundId, taxYear = "2022" }, "parameters", "parameters are not valid.");
        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer, world.Fund.System })
        {
            (await RequestAsync(token, valid)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        await BatchHttp.GrantAsync(south.Tenant.PublicId, ReturnReportId);
        await ShouldRefuseAsync(south.Admin, valid, "managedFundId", "The managed fund was not found.");
        await BatchHttp.SetCatalogAsync(ReturnReportId, active: true);
        (await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Admin, new { reportId = ReturnReportId, parameters = valid, cron = "0 8 1 * *", isActive = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await BatchHttp.RequestBatchAsync(world.Admin, ReturnReportId, valid)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await world.RiseAsync();
        await world.RunAsync(FundTaxWorld.Monday);

        var text = await PrintAsync(world);
        foreach (var words in new[]
                 {
                     "Fund Tax Return Report", "North Advisory", $"Fund: {world.Fund.Fund.Name} (NBF), NZD", "IRD number of the fund: not set",
                     "Stated to be a multi-rate PIE from: 2021-12-29", "Status: Through 2021-12-31. The year is not final.", "Generated: 2022-05-10 01:30 (UTC)",
                     "2021-12-29 to 2021-12-31", "The year is not final. A quarter of tax year 2022 is not applied yet.", "No file was made for this tax year."
                 })
        {
            text.ShouldContain(words);
        }
    }

    [Test]
    public async Task TheReportOfAFinalYear_HasTheYear_AndTheFilesMade_AndNamesNobody()
    {
        var world = await (await FundTaxWorld.YearAsync()).NameAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, ReturnReportId);
        (await TenantHttp.Send(
            HttpMethod.Post, $"{FundHttp.Path}/{world.FundId}/inland-revenue-files", world.Admin, new { kind = "InvestorCertificates", taxYear = 2022 }))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var text = await PrintAsync(world);

        foreach (var words in new[]
                 {
                     "IRD number of the fund: 049091850", "Status: Final", "33 Net tax liability/credit 120.53", "33 Net tax liability/credit 389.90",
                     "7 Total income/loss 12,500.00", "9 PIE tax paid / credited 510.43", "Unit holders with no IRD number stored: 2",
                     "Investor certificates 2022-03-31 5 Tess Admin", "Payment due on: 2022-04-30"
                 })
        {
            text.ShouldContain(words);
        }

        foreach (var holder in world.Holders)
        {
            text.ShouldNotContain(holder.Customer.Name);
        }

        foreach (var hidden in new[] { "Example", "35901981", "49098576", "136410132", "B NZD" })
        {
            text.ShouldNotContain(hidden);
        }
    }
}
