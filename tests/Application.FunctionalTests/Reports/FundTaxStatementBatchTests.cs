using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Tenants;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>Fund-tax-statements R18 (docs/features/fund-tax-statements.md): a Fund Tax Statement for every Customer with a tax line of the
/// year, by a batch that names the tax year.</summary>
[Parallelizable]
public class FundTaxStatementBatchTests : TestBase
{
    private static readonly Guid FundTaxStatementId = Guid.Parse("431c6a98-275f-4e9a-960e-dafd251fc316");
    private static readonly DateTimeOffset RunAt = new(2022, 5, 2, 1, 30, 0, TimeSpan.Zero);

    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await RequestBatchAsync(token, FundTaxStatementId, parameters))).ShouldBeError(field, message);

    [Test]
    public async Task ABatchOfTheYear_MakesAStatementForEachUnitHolder()
    {
        var world = await (await FundTaxWorld.YearAsync()).NameAsync();
        await TestApp.CreatePersonAsync(
            Domain.Enums.UserRole.Customer, "Una Other", "una@north-advisory.example", "Password1!", world.Fund.Tenant.Id, world.Fund.People.Adviser.Id);
        await GrantAsync(world.Fund.Tenant.PublicId, FundTaxStatementId);
        await GrantAsync(world.Fund.Tenant.PublicId, StatementId);
        await DisableAsync(world.E.Customer.PublicId);

        var batchId = await QueueBatchAsync(world.Admin, FundTaxStatementId, new { taxYear = 2022 });

        (await ReadBatchAsync(batchId)).ParametersJson.ShouldBe("""{"taxYear":2022}""");
        await RunBatchAsync(batchId, RunAt);
        var items = await ItemsAsync(batchId);
        items.Select(item => item.CustomerId).ShouldBe(world.Holders.Select(holder => holder.Customer.PublicId), ignoreOrder: true);
        foreach (var item in items)
        {
            (item.TriggerKind, item.Status, item.ErrorMessage, item.ScheduleId).ShouldBe(("Manual", "Succeeded", null, null));
            item.Parameters.ShouldBe($$"""{"customerId":"{{item.CustomerId}}","taxYear":2022}""");
        }

        (await PdfTextAsync(world.Fund.Tenant.PublicId, items.Single(item => item.CustomerId == world.B.Customer.PublicId).ExecutionId))
            .ShouldContain("Net tax paid for you 150.16 NZD");
        var listed = (await ReadAsync(world.Admin, "/reports/batches")).GetProperty("items").EnumerateArray().Single();
        (listed.GetProperty("parameters").GetRawText(), listed.GetProperty("succeeded").GetInt32()).ShouldBe(("""{"taxYear":2022}""", 5));

        // A year in which no unit holder has a line is a batch with no item.
        var empty = await QueueBatchAsync(world.Admin, FundTaxStatementId, new { taxYear = 2021 });
        await RunBatchAsync(empty, RunAt);
        (await ReadBatchAsync(empty)).StartedAt.ShouldNotBeNull();
        (await ItemsAsync(empty)).ShouldBeEmpty();

        // No choice of a Customer: the report is in no list of automatic reports, and nobody turns it off.
        (await ReadAutomaticReportsAsync(world.Admin, world.A.Customer.PublicId)).Select(row => row.ReportId).ShouldBe([StatementId]);
        (await SetAutomaticReportAsync(world.Admin, world.A.Customer.PublicId, FundTaxStatementId, new { enabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // everyCustomer says that a report takes the days of a period and a schedule; this one takes neither.
        (await ReadAsync(world.Admin, "/reports")).EnumerateArray()
            .ToDictionary(report => report.GetProperty("id").GetGuid(), report => report.GetProperty("everyCustomer").GetBoolean())
            .ShouldBe(new Dictionary<Guid, bool> { [FundTaxStatementId] = false, [StatementId] = true }, ignoreOrder: true);
        await SetCatalogAsync(FundTaxStatementId, active: true);
        (await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Admin, new
        {
            reportId = FundTaxStatementId, everyCustomer = true, parameters = new { period = "LastQuarter" }, cron = "0 8 1 * *", isActive = true
        })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ABatch_IsRefused_WhileAFundIsNotFinal()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await GrantAsync(world.Fund.Tenant.PublicId, FundTaxStatementId);
        var next = DateTime.UtcNow.Year + 1;

        await ShouldRefuseAsync(
            world.Admin, new { taxYear = 2022 }, "taxYear", $"The tax of {world.Fund.Fund.Name} for tax year 2022 is not applied through 31 March 2022 yet.");
        await ShouldRefuseAsync(world.Admin, new { }, "taxYear", "taxYear is required.");
        await ShouldRefuseAsync(world.Admin, new { taxYear = 2008 }, "taxYear", "taxYear must be 2009 or later.");
        await ShouldRefuseAsync(world.Admin, new { taxYear = next }, "taxYear", $"Tax year {next} can be reported from 2 April {next}.");
        await ShouldRefuseAsync(world.Admin, new { taxYear = "2022" }, "parameters", "parameters are not valid.");
        await ShouldRefuseAsync(
            world.Admin, new { customerId = world.A.Customer.PublicId, taxYear = 2022 }, "customerId", "A batch names no customer.");
        foreach (var parameters in new object[] { new { taxYear = 2022, from = "2021-04-01" }, new { taxYear = 2022, to = "2022-03-31" }, new { taxYear = 2022, period = "LastQuarter" } })
        {
            await ShouldRefuseAsync(world.Admin, parameters, "parameters", "unknown field.");
        }

        foreach (var token in new[] { world.Fund.Adviser, world.Fund.Customer })
        {
            (await RequestBatchAsync(token, FundTaxStatementId, new { taxYear = 2022 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }
}
