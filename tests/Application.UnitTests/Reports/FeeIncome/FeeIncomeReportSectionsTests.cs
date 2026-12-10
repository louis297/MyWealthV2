using MyWealthV2.Application.Fees.Income;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeIncomeReportTests;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.FeeIncome;

/// <summary>Fee-income-report R29, R33 d–f, R37–R40, on the content of the report, with §1.1 as the fixture: the rows by
/// adviser and by customer, the fees taken to date, what to know, and the two checks.</summary>
public class FeeIncomeReportSectionsTests
{
    private static readonly string[] AmountColumns =
        ["Accrued", "Unpaid at the start", "Billed", "Collected", "Waived", "Unpaid at the end", "Brokerage", "Fees taken"];

    private static readonly string[] Closing =
    [
        "Every amount is before GST. The platform works out no GST.",
        "An advisory fee that is accrued and not billed, and a fee that is billed and not collected, are in no account balance.",
        "A fee given back to a customer with an adjustment is not taken off these figures.",
        "This report is the platform's own record. It is not a report under a regulation, it is not a set of accounts, and it is not advice."
    ];

    private const string SentenceE =
        "The platform takes fees from customers' cash and leaves the money in the firm's trust account. It keeps no record of what the firm has moved out to its own account, so it does not say how much is still there. The bank reconciliation lists the fees taken among its known differences, and a transfer the firm made as an ignored statement line.";

    /// <summary>R37, R33 d: a row per Adviser, then the firm's row from the amounts.</summary>
    [Test]
    public void SectionFour_HasARowPerAdviser_AndTheRowOfTheFirm()
    {
        var section = Section(Build(), 4);

        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Adviser", "Customers", .. AmountColumns]);
        table.Rows.ShouldBe([
            Row("Ann Adviser", "1", "1,228.50", "0.00", "1,095.56", "1,096.31", "0.00", "0.00", "76.25", "1,172.56"),
            Row("Ben Adviser", "1", "460.00", "50.00", "460.00", "360.00", "50.00", "100.00", "0.00", "360.00"),
            Row("The firm", "", "1,688.50", "50.00", "1,555.56", "1,456.31", "50.00", "100.00", "76.25", "1,532.56")
        ]);
        Texts(section).ShouldBe([
            "A customer counts under the adviser they are assigned to on 2026-10-03, for the whole period. The platform keeps no history of assignments."
        ]);
    }

    /// <summary>R37: a Customer with no Adviser is said, and with no Adviser entry the section says so.</summary>
    [Test]
    public void SectionFour_SaysWhenACustomerHasNoAdviser_AndWhenThereIsNoEntry()
    {
        var example = Example;
        var orphan = example with { ByCustomer = [.. example.ByCustomer, new FeeIncomeCustomer(Guid.NewGuid(), "Cal Customer", null, AnnAmounts)] };

        Texts(Section(Build(orphan), 4)).LastOrDefault().ShouldBe("A customer with no adviser is in the line of the firm only.");
        var empty = Section(Build(example with { ByAdviser = [] }), 4);
        Tables(empty).ShouldBeEmpty();
        Texts(empty).ShouldBe(["No adviser has a customer with a fee in this period."]);
    }

    /// <summary>R38: a row per Customer with the name of their Adviser.</summary>
    [Test]
    public void SectionFive_HasARowPerCustomer()
    {
        var example = Example;
        var orphan = example with
        {
            ByCustomer = [.. example.ByCustomer, new FeeIncomeCustomer(Guid.NewGuid(), "Cal Customer", null, AnnAmounts with { Billed = null })]
        };

        var table = Tables(Section(Build(orphan), 5)).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Customer", "Adviser", .. AmountColumns]);
        table.Rows.ShouldBe([
            Row("Amy Customer", "Ann Adviser", "1,228.50", "0.00", "1,095.56", "1,096.31", "0.00", "0.00", "76.25", "1,172.56"),
            Row("Bea Customer", "Ben Adviser", "460.00", "50.00", "460.00", "360.00", "50.00", "100.00", "0.00", "360.00"),
            Row("Cal Customer", "", "1,228.50", "0.00", "not available", "1,096.31", "0.00", "0.00", "76.25", "1,172.56")
        ]);
        Texts(Section(Build(example with { ByCustomer = [] }), 5)).ShouldBe(["No customer has a fee in this period."]);
    }

    /// <summary>R39, R33 e: the fees taken from the first day, per currency.</summary>
    [Test]
    public void SectionSix_HasTheFeesTakenToTheLastDay()
    {
        var section = Section(Build(), 6);

        var table = Tables(section).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Currency", "Advisory fees collected", "Brokerage charged", "Fees taken"]);
        table.Rows.ShouldBe([Row("NZD", "1,285.00", "70.00", "1,355.00"), Row("USD", "164.00", "12.50", "176.50")]);
        Texts(section).ShouldBe(["From the first day through 2026-09-30.", SentenceE]);
    }

    /// <summary>R40, R33 f: with nothing missing, only the fixed sentences.</summary>
    [Test]
    public void SectionSeven_WithNothingMissing_HasTheFixedSentences()
    {
        Texts(Section(Build(), 7)).ShouldBe(Closing);
    }

    /// <summary>R40: what may be missing, before the fixed sentences.</summary>
    [Test]
    public void SectionSeven_SaysWhatIsMissing()
    {
        var example = Example;
        var read = example with
        {
            Amounts = example.Amounts with { Billed = null, Collected = null, Taken = null },
            NotAccruedAccounts = 2,
            IncompleteAccruals = 30
        };

        Texts(Section(Build(read), 7)).ShouldBe([
            "2 accounts are not accrued through 2026-09-30. The accrued fee of this report is short of their days.",
            "An amount of this period could not be converted, so billed in the period, collected in the period and fees taken in the period could not be added up. Section 2 has every currency.",
            "30 days of an account were accrued on a value with a holding left out. Their fee is not worked out again.",
            .. Closing
        ]);
        Texts(Section(Build(example with { NotAccruedAccounts = 1, IncompleteAccruals = 1 }), 7)).Take(2).ShouldBe([
            "1 account is not accrued through 2026-09-30. The accrued fee of this report is short of their days.",
            "1 day of an account was accrued on a value with a holding left out. Their fee is not worked out again."
        ]);
    }

    /// <summary>R29: a currency that does not add up, and fees taken that are not the sum of their two parts, are named.</summary>
    [Test]
    public void TheChecks_NameWhatDoesNotAddUp()
    {
        var example = Example;
        var nzd = example.Currencies[0];
        var broken = example with
        {
            Currencies = [nzd with { UnpaidAtEnd = 99.00m }, example.Currencies[1] with { Taken = 176.00m }],
            Amounts = example.Amounts with { Taken = 1_532.00m }
        };

        Build(broken).CheckFailure.ShouldBe(
            "The figures of this report do not add up: the row of NZD; the fees taken of USD; the fees taken of the firm.");
        Build(example with { Amounts = example.Amounts with { Collected = null, Taken = null } }).CheckFailure.ShouldBeNull();
    }
}
