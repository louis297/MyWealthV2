using System.Net;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Reports.CustomerPerformance;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports;

/// <summary>Fund-tax-statements R15 to R17 and R19 to R22 (docs/features/fund-tax-statements.md): the Fund Tax Statement by a request,
/// on the year of §1.1 six years early.</summary>
[Parallelizable]
public class FundTaxStatementTests : TestBase
{
    private static readonly Guid StatementId = Guid.Parse("431c6a98-275f-4e9a-960e-dafd251fc316");
    private static readonly DateTimeOffset RunAt = new(2022, 5, 2, 1, 30, 0, TimeSpan.Zero);

    private static Task<HttpResponseMessage> RequestAsync(string? token, object parameters) =>
        TenantHttp.Send(HttpMethod.Post, "/reports/request", token, new { reportId = StatementId, parameters });

    private static async Task<Guid> QueueAsync(string token, User customer) =>
        (await FundHttp.JsonAsync(await RequestAsync(token, new { customerId = customer.PublicId, taxYear = 2022 }), HttpStatusCode.Accepted))
        .GetProperty("id").GetGuid();

    private static async Task ShouldRefuseAsync(string token, object parameters, string field, string message) =>
        (await CorporateActionHttp.ErrorsAsync(await RequestAsync(token, parameters))).ShouldBeError(field, message);

    private static async Task<string> PrintAsync(FundTaxWorld world, string token, User customer)
    {
        var execution = await QueueAsync(token, customer);
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);
        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.TriggerKind, row.Status, row.ErrorMessage, row.AsOf).ShouldBe(("Manual", "Succeeded", null, null));
        row.Parameters.ShouldBe($$"""{"customerId":"{{customer.PublicId}}","taxYear":2022}""");
        return await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
    }

    [Test]
    public async Task TheStatementsOfTheYear_AreAskedForByWhoeverReadsTheCustomer()
    {
        var world = await (await FundTaxWorld.YearAsync()).NameAsync();
        (await RequestAsync(world.Admin, new { customerId = world.A.Customer.PublicId, taxYear = 2022 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, StatementId);

        // R17, R20: B was taxed at two rates.
        var ofB = await PrintAsync(world, world.Admin, world.B.Customer);
        foreach (var line in new[]
                 {
                     "Fund Tax Statement", "Customer: Bo Example", "IRD number: 049098576", "Tax year: 2022 (1 April 2021 to 31 March 2022)",
                     "Generated: 2022-05-02 01:30 (UTC)", $"Fund: {world.Fund.Fund.Name}", "IRD number of the fund: 049091850", "Account: B NZD",
                     $"Reference: {await FundTaxDb.ReferenceAsync(world.B.AccountId)}", "Rate at the end of the year: 28 %", "Your rate changed in the year.",
                     "Taxable income 2,915.38 NZD", "Tax before credits 720.24 NZD", "Net tax paid for you 150.16 NZD",
                     "By cancelling 152.4096 units and issuing 9.4721 units.", "17.5 % 915.00 160.13 170.00 -9.87", "28 % 2,000.38 560.11 400.08 160.03",
                     "The rate on file for you is 28 %, which you told North Advisory on 2022-02-10."
                 })
        {
            ofB.ShouldContain(line);
        }

        foreach (var other in new[] { "Ada", "35901981", "D NZD", world.A.Customer.Name })
        {
            ofB.ShouldNotContain(other);
        }

        // R16: the Customer's own, and an Adviser's Customers; a company and one that left get a statement too.
        (await PrintAsync(world, world.Fund.Customer, world.A.Customer)).ShouldContain("Net tax paid for you 492.31 NZD");
        var ofD = await PrintAsync(world, world.Fund.Adviser, world.D.Customer);
        ofD.ShouldContain("Customer: Delta Example Limited");
        ofD.ShouldContain("IRD number: held by North Advisory, not shown here");
        ofD.ShouldContain("Taxable income 1,166.12 NZD");
        var ofE = await PrintAsync(world, world.Admin, world.E.Customer);
        ofE.ShouldContain("Paid to Inland Revenue as tax when you");
        ofE.ShouldContain("Net tax paid for you 0.00 NZD");
        ofE.ShouldNotContain("235.20");
        foreach (var token in new[] { world.Fund.Customer, world.Fund.Adviser })
        {
            (await RequestAsync(token, new { customerId = world.B.Customer.PublicId, taxYear = 2022 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        // R16: the form, then the clock.
        var id = world.A.Customer.PublicId;
        var next = DateTime.UtcNow.Year + 1;
        await ShouldRefuseAsync(world.Admin, new { taxYear = 2022 }, "customerId", "customerId is required.");
        await ShouldRefuseAsync(world.Admin, new { customerId = id }, "taxYear", "taxYear is required.");
        await ShouldRefuseAsync(world.Admin, new { customerId = id, taxYear = 2008 }, "taxYear", "taxYear must be 2009 or later.");
        await ShouldRefuseAsync(world.Admin, new { customerId = id, taxYear = next }, "taxYear", $"Tax year {next} can be reported from 2 April {next}.");
        await ShouldRefuseAsync(world.Admin, new { customerId = id, taxYear = "2022" }, "parameters", "parameters are not valid.");
        await ShouldRefuseAsync(world.Admin, new { customerId = id, taxYear = 2022, fundId = world.FundId }, "parameters", "unknown field.");

        // R15: no schedule, whatever the catalog row allows.
        await BatchHttp.SetCatalogAsync(StatementId, active: true);
        (await TenantHttp.Send(HttpMethod.Post, "/reports/schedules", world.Admin, new
        {
            reportId = StatementId, parameters = new { customerId = id, taxYear = 2022 }, cron = "0 8 1 * *", isActive = true
        })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>R16, R17, R22: a year that is not final is refused, at the request and again when the statement is made; a Customer of no
    /// fund gets a statement of nothing.</summary>
    [Test]
    public async Task AYearThatIsNotFinal_IsRefused()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, StatementId);
        var message = $"The tax of {world.Fund.Fund.Name} for tax year 2022 is not applied through 31 March 2022 yet.";

        await ShouldRefuseAsync(world.Admin, new { customerId = world.A.Customer.PublicId, taxYear = 2022 }, "taxYear", message);
        (await RequestAsync(world.Fund.Customer, new { customerId = world.B.Customer.PublicId, taxYear = 2022 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var execution = await FundTaxStatementDb.StoreExecutionAsync(world.Fund.Tenant.Id, StatementId, world.A.Customer.PublicId, 2022);
        await FixedClockReportJob.ExecuteAsync(execution, RunAt);

        var row = await PerformanceReportHttp.ReadExecutionAsync(execution);
        (row.Status, row.ErrorMessage, row.ResultKey, await PerformanceReportHttp.ReadFailureKindAsync(execution))
            .ShouldBe(("Failed", message, null, "Refused"));

        var other = await TestApp.CreatePersonAsync(UserRole.Customer, "Una Other", "una@north-advisory.example", "Password1!", world.Fund.Tenant.Id, world.Fund.People.Adviser.Id);
        var text = await PrintAsync(world, world.Admin, other);
        text.ShouldContain("Customer: Una Other");
        text.ShouldContain("IRD number: not held by North Advisory");
        text.ShouldContain("No income of a managed fund was attributed to you in this tax year.");
        text.ShouldNotContain("at least once a year");
        text.ShouldNotContain("Your funds");
    }
}

/// <summary>What the tests of the reports of the tax of a fund store.</summary>
internal static class FundTaxStatementDb
{
    /// <summary>An execution as a request stored it before the state of the fund changed.</summary>
    public static Task<Guid> StoreExecutionAsync(int tenantId, Guid reportId, Guid customerId, int taxYear) => FundIncomeDb.InDbAsync(async db =>
    {
        var report = db.Reports.Single(row => row.PublicId == reportId);
        var execution = ReportExecution.Queue(
            tenantId, report.Id, "Manual", $$"""{"customerId":"{{customerId}}","taxYear":{{taxYear}}}""", triggeredByUserId: null);
        execution.CreatedBy = "test";
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync();
        return execution.PublicId;
    });
}
