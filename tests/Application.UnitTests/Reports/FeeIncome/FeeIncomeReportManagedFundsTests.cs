using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FeeIncome;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeIncomeReportTests;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.FeeIncome;

/// <summary>Fund-charges R33, fee-income-report R46: what the report says about the management fee of the firm's managed funds, and
/// that it says nothing for a firm with no such fee.</summary>
public class FeeIncomeReportManagedFundsTests
{
    private const string Title = "8. Management fees of managed funds";

    private static List<string> Titles(FeeIncomeContent content) => content.Sections.Select(section => section.Title).ToList();

    private static List<string> WhatToKnow(FeeIncomeRead read) => Texts(Build(read).Sections[6]);

    [Test]
    public void AFirmWithNoFund_HasNoneOfIt()
    {
        var content = Build();

        Titles(content).ShouldNotContain(Title);
        Texts(content.Sections[0]).ShouldNotContain("From the firm's managed funds");
        Titles(Build(WithFunds)).ShouldBe([.. Titles(content), Title]);
    }

    [Test]
    public void SectionOne_HasAThirdHeading_WithTheTwoAmountsOfTheFirm()
    {
        var section = Build(WithFunds).Sections[0];

        section.Blocks.OfType<PerformanceText>().Where(text => text.Heading).Select(text => text.Text)
            .ShouldBe(["Taken from customers' cash", "The advisory fee", "From the firm's managed funds"]);
        Tables(section).Count.ShouldBe(3);
        Tables(section)[2].Rows.ShouldBe([
            Row("Management fees accrued for the days of the period", "1,013.24"), Row("Management fees paid in the period", "930.24")
        ]);
    }

    [Test]
    public void SectionEight_HasARowPerFund_InItsOwnCurrency()
    {
        var section = Build(WithFunds).Sections[^1];

        section.Title.ShouldBe(Title);
        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Fund", "Currency", "Payable at the start", "Accrued", "Paid", "Payable at the end"]);
        table.Rows.ShouldBe([
            Row("North Balanced Fund", "NZD", "29.98630137", "930.23698630", "930.24", "29.98328767"),
            Row("North Growth Fund", "USD", "0.00000000", "50.00000000", "0.00", "50.00000000")
        ]);
        Texts(section).ShouldBe([
            "Each row is in the base currency of its fund. Payable at the start, plus accrued, less paid, is payable at the end.",
            "The management fee of a fund is accrued inside its unit price every day and paid to the firm after each month.",
            "The expenses of a fund are not income of the firm and are in no figure of this report.",
            "A customer who holds units of a fund pays the advisory fee on their value too. Both fees are in this report."
        ]);
    }

    [Test]
    public void AFundThatIsBehind_MakesTheReportIncomplete_AndSectionSevenSaysSo()
    {
        var read = WithFunds;

        Build(read).Status.ShouldBe(FeeIncomeReportStatus.Complete);
        Build(read with { ManagedFunds = read.ManagedFunds with { NotAccrued = 1 } }).Status.ShouldBe(FeeIncomeReportStatus.Incomplete);
        WhatToKnow(read with { ManagedFunds = read.ManagedFunds with { NotAccrued = 1, IncompleteAccruals = 1 } }).Take(2).ShouldBe([
            "1 managed fund is not valued through 2026-09-30. The management fee of this report is short of their days.",
            "1 day of a managed fund was accrued on a value with something left out. Their fee is not worked out again."
        ]);
        WhatToKnow(read with { ManagedFunds = read.ManagedFunds with { NotAccrued = 2, IncompleteAccruals = 30 } }).Take(2).ShouldBe([
            "2 managed funds are not valued through 2026-09-30. The management fee of this report is short of their days.",
            "30 days of a managed fund were accrued on a value with something left out. Their fee is not worked out again."
        ]);
        Build(read with { ManagedFunds = read.ManagedFunds with { IncompleteAccruals = 30 } }).Status.ShouldBe(FeeIncomeReportStatus.Complete);
    }

    /// <summary>An amount of the firm with no value: section 8 still has each fund in its own currency.</summary>
    [Test]
    public void AnAmountWithNoValue_IsNotAvailable_AndSaid()
    {
        var read = WithFunds;
        var content = Build(read with { ManagedFunds = read.ManagedFunds with { Accrued = null } });

        content.Status.ShouldBe(FeeIncomeReportStatus.Incomplete);
        Tables(content.Sections[0])[2].Rows[0].ShouldBe(Row("Management fees accrued for the days of the period", "not available"));
        Texts(content.Sections[6])[0].ShouldBe(
            "An amount of this period could not be converted, so management fees accrued for the days of the period could not be added up. Section 2 has every currency, and section 8 every fund.");
    }

    [Test]
    public void ARowThatDoesNotAddUp_IsNamed()
    {
        var read = WithFunds;
        var funds = read.ManagedFunds;
        var broken = read with { ManagedFunds = funds with { Funds = [funds.Funds[0] with { PayableAtEnd = 29.98m }, funds.Funds[1]] } };

        Build(read).CheckFailure.ShouldBeNull();
        Build(broken).CheckFailure.ShouldBe("The figures of this report do not add up: the management fee of North Balanced Fund.");
    }
}
