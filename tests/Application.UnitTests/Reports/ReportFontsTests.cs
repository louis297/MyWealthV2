using MyWealthV2.Application.Reports.AdviserBalances;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.CustomerTransactions;
using MyWealthV2.Application.Reports.FeeIncome;
using MyWealthV2.Application.Reports.FundsUnderManagement;
using MyWealthV2.Application.Reports.Tax.CustomerFif;
using MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;
using MyWealthV2.Application.UnitTests.Reports.CustomerStatement;
using MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.UnitTests.Reports.FeeIncome;
using MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;
using MyWealthV2.Application.UnitTests.Reports.Tax.CustomerFif;
using MyWealthV2.Application.UnitTests.Reports.Tax.CustomerIncomeSummary;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports;

/// <summary>
/// Every PDF report prints a name in Chinese or Japanese characters (rich-demo-seed R11 seeds one): the text has a font
/// with those glyphs behind Lato, and the report is made rather than refused for a glyph it cannot draw.
/// </summary>
public class ReportFontsTests
{
    private const string Name = "陈美玲";

    private static readonly DateTimeOffset At = new(2026, 7, 8, 1, 15, 0, TimeSpan.Zero);

    private static void ShouldPrintTheName(Func<byte[]> render)
    {
        var pdf = Should.NotThrow(render);

        using var document = PdfDocument.Open(pdf);
        var text = string.Concat(document.GetPages().Select(page => page.Text)).Replace(" ", "", StringComparison.Ordinal);
        text.ShouldContain(Name);
    }

    /// <summary>Reports §9.3: a character that no font of the reports has does not stop a report.</summary>
    [TestCase("\u2611", TestName = "{m}(a ticked box)")]
    [TestCase("\U0001F642", TestName = "{m}(an emoji)")]
    [TestCase("\uAE40\uBBFC\uC900", TestName = "{m}(a Korean name)")]
    [TestCase("\uF0B7", TestName = "{m}(a bullet of Word)")]
    public void ACharacterThatNoFontHas_LeavesTheReportAndTheRestOfItsTextWhole(string characters)
    {
        var pdf = Should.NotThrow(() =>
            CustomerStatementPdf.Render(StatementFixture.Build() with { CustomerName = $"Before {characters} {Name} after" }));

        using var document = PdfDocument.Open(pdf);
        var text = string.Concat(document.GetPages().Select(page => page.Text)).Replace(" ", "", StringComparison.Ordinal);
        text.ShouldContain("Before");
        text.ShouldContain($"{Name}after");
    }

    [Test]
    public void TheFundsUnderManagementReport_PrintsAPaymentOfACustomerWithACjkName()
    {
        var example = FundsReportFixture.Example;
        var flows = example.LargestFlows with { In = [example.LargestFlows.In[0] with { CustomerName = Name }, .. example.LargestFlows.In.Skip(1)] };

        ShouldPrintTheName(() => FundsUnderManagementPdf.Render(FundsReportFixture.Build(example with { LargestFlows = flows })));
    }

    [Test]
    public void TheFeeIncomeReport_PrintsACustomerWithACjkName()
    {
        var example = FeeReportFixture.Example;
        var customers = example.ByCustomer.Select((entry, index) => index == 0 ? entry with { Name = Name } : entry).ToList();

        ShouldPrintTheName(() => FeeIncomePdf.Render(FeeReportFixture.Build(example with { ByCustomer = customers })));
    }

    [Test]
    public void ThePerformanceReport_PrintsACjkName() =>
        ShouldPrintTheName(() => CustomerPerformancePdf.Render(CustomerPerformance.PerformanceReportFixture.Build() with { CustomerName = Name }));

    [Test]
    public void TheCustomerStatement_PrintsACjkName() =>
        ShouldPrintTheName(() => CustomerStatementPdf.Render(StatementFixture.Build() with { CustomerName = Name }));

    [Test]
    public void TheTradeConfirmation_PrintsACjkName() =>
        ShouldPrintTheName(() => TradeConfirmationPdf.Render(TradeConfirmationFixture.Confirmation() with { CustomerName = Name }));

    [Test]
    public void TheFifReport_PrintsACjkName() =>
        ShouldPrintTheName(() => CustomerFifPdf.Render(FifReportFixture.Build(FifReportFixture.Example) with { CustomerName = Name }));

    [Test]
    public void TheIncomeSummary_PrintsACjkName() =>
        ShouldPrintTheName(() => CustomerIncomeSummaryPdf.Render(IncomeSummaryFixture.Build(IncomeSummaryFixture.Example) with { CustomerName = Name }));

    [Test]
    public void TheCustomerTransactionsReport_PrintsACjkName() =>
        ShouldPrintTheName(() => CustomerTransactionsPdf.Render(new CustomerTransactionsPdfModel(
            "North Advisory", At, Name, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31), IncludeClosedAccounts: false, [])));

    [Test]
    public void TheAdviserBalancesReport_PrintsACjkName() =>
        ShouldPrintTheName(() => AdviserBalancesPdf.Render(new AdviserBalancesPdfModel("North Advisory", Name, At, At, false, [], [], [])));
}
