using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.ManagedFunds;
using MyWealthV2.Application.FunctionalTests.Reports.Batches;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxHttp;
using static MyWealthV2.Application.FunctionalTests.Reports.TradeConfirmation.TradeConfirmationHttp;

namespace MyWealthV2.Application.FunctionalTests.TaxYears;

/// <summary>Fund-tax-statements R42 to R44 (docs/features/fund-tax-statements.md): the income of managed funds beside the dividends and
/// the interest of a tax year, in the read and in the Tax Year Income Summary.</summary>
[Parallelizable]
public class ManagedFundTaxTests : TestBase
{
    private static readonly Guid SummaryReportId = Guid.Parse("4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55");

    private static async Task<string> PrintAsync(FundTaxWorld world, Guid customerId)
    {
        var response = await TenantHttp.Send(
            HttpMethod.Post, "/reports/request", world.Admin, new { reportId = SummaryReportId, parameters = new { customerId, taxYear = 2022 } });
        var execution = (await FundHttp.JsonAsync(response, HttpStatusCode.Accepted)).GetProperty("id").GetGuid();
        await using var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportJob>().Execute(execution);
        return await PdfTextAsync(world.Fund.Tenant.PublicId, execution);
    }

    private static JsonElement PartOf(JsonElement year)
    {
        Fields(year)[^1].ShouldBe("managedFundTax");
        return year.GetProperty("managedFundTax");
    }

    private static string Raw(JsonElement item, string field) => item.GetProperty(field).GetRawText();

    [Test]
    public async Task TheTaxYear_HasTheSummariesOfTheFunds_AndNoFigureOfThemInATotal()
    {
        var world = await FundTaxWorld.YearAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, SummaryReportId);
        var customer = world.B.Customer;
        var other = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Una Other", "una@north-advisory.example", "Password1!", world.Fund.Tenant.Id, world.Fund.People.Adviser.Id);

        var year = await TaxYearHttp.ReadAsync(world.Admin, customer.PublicId, 2022);

        var part = PartOf(year);
        Fields(part).ShouldBe(["summaries", "notices"]);
        var summary = part.GetProperty("summaries").EnumerateArray().ShouldHaveSingleItem();
        var own = Items(await FundChargeHttp.GetAsync(world.Admin, $"/accounts/{world.B.AccountId}/fund-tax-summaries")).ShouldHaveSingleItem();
        foreach (var field in Fields(summary))
            Raw(summary, field).ShouldBe(Raw(own, field), field);
        Fields(own).Except(Fields(summary)).ShouldBe(["lines"]);
        (Number(summary, "attributedIncome"), Number(summary, "netTax")).ShouldBe((2_915.38m, 150.16m));
        part.GetProperty("notices").GetArrayLength().ShouldBe(0);

        // R42: interest and income are those of a Customer with no fund.
        var without = await TaxYearHttp.ReadAsync(world.Admin, other.PublicId, 2022);
        PartOf(without).GetRawText().ShouldBe("""{"summaries":[],"notices":[]}""");
        foreach (var field in new[] { "interest", "income" })
            Raw(year, field).ShouldBe(Raw(without, field), field);

        var text = await PrintAsync(world, customer.PublicId);
        foreach (var words in new[]
                 {
                     "8. Income attributed by managed funds", "2915.38", "150.16", "570.08", "It is in no total of sections 1 to 5.",
                     "Section 8 lists income that managed funds of North Advisory attributed to you.", "Status: Complete"
                 })
        {
            text.ShouldContain(words);
        }

        text.ShouldNotContain("is not applied through");
        (await PrintAsync(world, other.PublicId)).ShouldNotContain("managed funds");
    }

    /// <summary>R42, R43: a year that is not final gives a notice, and the income stays complete.</summary>
    [Test]
    public async Task AFundThatIsNotFinal_IsANotice()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await BatchHttp.GrantAsync(world.Fund.Tenant.PublicId, SummaryReportId);
        var customerId = world.A.Customer.PublicId;
        PartOf(await TaxYearHttp.ReadAsync(world.Fund.Customer, customerId, 2022)).GetRawText().ShouldBe("""{"summaries":[],"notices":[]}""");
        await world.RiseAsync();
        await world.RunAsync(FundTaxWorld.Monday);

        var year = await TaxYearHttp.ReadAsync(world.Fund.Customer, customerId, 2022);

        var part = PartOf(year);
        (part.GetProperty("summaries").GetArrayLength(), part.GetProperty("summaries")[0].GetProperty("final").GetBoolean()).ShouldBe((1, false));
        Raw(part, "notices").ShouldBe($$"""[{"notice":"FundTaxYearNotFinal","managedFundId":"{{world.FundId}}"}]""");
        year.GetProperty("income").GetProperty("complete").GetBoolean().ShouldBeTrue();
        (await PrintAsync(world, customerId)).ShouldContain(
            $"{world.Fund.Fund.Name}: The tax of this fund is not applied through 31 March 2022 yet. Section 8 shows the quarters applied so far.");
    }
}
