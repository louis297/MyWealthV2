using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.FundTaxStatement;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.FundTaxStatement;

/// <summary>Fund-tax-statements R17 and R19 to R22 (docs/features/fund-tax-statements.md): the words of a Fund Tax Statement, on the unit
/// holders of §1.1.</summary>
public class FundTaxStatementContentTests
{
    private const string Closing = "Check this against your own records. If it is not what you expect, tell Demo Wealth Limited.";
    private const string Dates = "Every date is a UTC date. The tax year of a fund runs from 1 April to 31 March by UTC date.";
    private const string NoAdvice =
        "This statement is not tax advice. It lists the income that a managed fund of Demo Wealth Limited attributed to you in the tax year, the tax the fund paid for you and the credits it used.";
    private const string Pie =
        "Demo Wealth Limited states that North Balanced Fund is a multi-rate portfolio investment entity (PIE) from 2027-12-29. The tax year of the fund ends on 31 March.";
    private const string RateUsed =
        "The fund taxed you at the rate Demo Wealth Limited had for you: the rate you told Demo Wealth Limited, or 28% when it had no rate or no IRD number for you.";
    private const string ToInlandRevenue =
        "Demo Wealth Limited gives these figures to Inland Revenue. For a person who is a New Zealand tax resident, Inland Revenue works the tax on this income out again at the person's own rate when it assesses the income tax of the year, and charges or refunds the difference.";
    private const string NotTaxed =
        "Income under \"Not taxed by the fund\" was attributed to you and no tax was paid on it. It is yours to include in your tax return, with the credits shown beside it.";
    private const string WhenYouLeft =
        "An amount under \"Paid to Inland Revenue as tax when you left\" is the value of units that were left when you were treated as having left the fund. It was paid as tax for you, and you may claim it as a credit.";
    private const string NotAForm = "This statement is not a form of Inland Revenue.";
    private const string YearlyAsk =
        "Tell Demo Wealth Limited your rate at least once a year, and at once when it changes. A rate that you tell Demo Wealth Limited applies from the first day of the quarter in which you tell it.";

    private static readonly DateTimeOffset GeneratedAt = new(2028, 5, 2, 1, 30, 0, TimeSpan.Zero);
    private static readonly FirmDetails Firm = new("Demo Wealth Limited", "1 Example Street\nWellington 6011", "Questions: tax@demo.example", null);

    private static InvestorRate Notified(decimal rate) => new(
        rate,
        InvestorRateBasis.Notified,
        InvestorRateNotice.Record(
            7, 11, CustomerTaxProfile.Create(7, 11, TaxResidency.NewZealand, true, null, 5, GeneratedAt), rate == 0m ? HolderKind.Company : null, rate, new DateOnly(2028, 2, 10), 5,
            new DateOnly(2028, 5, 2), GeneratedAt));

    private static FundTaxStatementFund Of(int account, string name, params FundTaxQuarter[] quarters) => new(
        "North Balanced Fund", "NBF", IrdNumber.TryParse("49091850"), Wednesday, name, "J8N3R5TWD-2028",
        UnitHolderTaxSummary.From([.. quarters.SelectMany(quarter => quarter.Lines).Where(line => line.AccountId == account)], final: true));

    private static FundTaxStatementSources Sources(InvestorRate rate, params FundTaxStatementFund[] funds) =>
        new("Demo Advisory", Firm, "Bo Example", IrdNumber.TryParse("49098576"), true, 2028, rate, true, funds);

    private static FundTaxStatementSources Bo() => Sources(Notified(28m), Of(B, "B NZD", Applied(), AppliedFourthQuarter()));

    private static List<string> Sentences(TradeConfirmationContent content) => content.Blocks.OfType<TradeConfirmationText>().Select(block => block.Text).ToList();

    private static List<string> Headings(TradeConfirmationContent content) => content.Blocks
        .Select(block => block switch
        {
            TradeConfirmationHeading heading => heading.Text, TradeConfirmationSubheading heading => "- " + heading.Text, _ => ""
        })
        .Where(text => text.Length > 0).ToList();

    private static List<(string, string)> Lines(TradeConfirmationContent content, int index) =>
        content.Blocks.OfType<TradeConfirmationLines>().ElementAt(index).Lines.Select(line => (line.Label, line.Value)).ToList();

    [Test]
    public void TheStatementOfAUnitHolder_WhoseRateChanged()
    {
        var content = FundTaxStatementReport.Build(Bo(), GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street", "Wellington 6011", "Questions: tax@demo.example"]);
        (content.Title, content.CustomerName, content.FooterTitle, content.CheckFailure)
            .ShouldBe(("Fund Tax Statement", "Bo Example", "Fund Tax Statement 2028", null));
        content.Header.ShouldBe(
            ["Customer: Bo Example", "IRD number: 049098576", "Tax year: 2028 (1 April 2027 to 31 March 2028)", "Generated: 2028-05-02 01:30 (UTC)"]);
        Headings(content).ShouldBe(
        [
            "About this statement", "Your funds", "- Fund: North Balanced Fund (NBF)", "- Total for the year", "- At each rate", "- Each quarter", "Your rate"
        ]);
        Sentences(content).ShouldBe(
        [
            NoAdvice, Pie, RateUsed, ToInlandRevenue, NotAForm, "IRD number of the fund: 049091850", "Account: B NZD", "Reference: J8N3R5TWD-2028",
            "Rate at the end of the year: 28 %", "Your rate changed in the year.",
            "The rate on file for you is 28 %, which you told Demo Wealth Limited on 2028-02-10. If it is no longer the right rate for you, tell Demo Wealth Limited.",
            YearlyAsk, Closing, Dates
        ]);
        Lines(content, 0).ShouldBe(
        [
            ("Taxable income", "2,915.38 NZD"), ("Fees charged to you by the fund", "0.00 NZD"), ("Tax before credits", "720.24 NZD"),
            ("Foreign tax credits used", "350.05 NZD"), ("Imputation credits used", "220.03 NZD"), ("Net tax paid for you", "150.16 NZD"),
            ("How the tax was taken", "By cancelling 152.4096 units and issuing 9.4721 units.")
        ]);
        var tables = content.Blocks.OfType<TradeConfirmationTable>().ToList();
        tables.Count.ShouldBe(2);
        tables[0].Columns.ShouldBe(["Rate", "Income (NZD)", "Tax before credits", "Credits used", "Net tax"]);
        tables[0].Rows.ShouldBe([["17.5 %", "915.00", "160.13", "170.00", "-9.87"], ["28 %", "2,000.38", "560.11", "400.08", "160.03"]]);
        tables[1].Columns.ShouldBe(
            ["Quarter", "Attributed (NZD)", "Rate", "Tax", "Foreign tax credits used", "Imputation credits used", "Net tax", "What the fund did"]);
        tables[1].Rows.ShouldBe(
        [
            ["2027-12-29 to 2027-12-31", "915.00", "17.5 %, you told us", "160.13", "100.00", "70.00", "-9.87", "Units issued: 9.4721 units at 1.0420 on 2028-01-03"],
            ["2028-01-01 to 2028-03-31", "2,000.38", "28 %, you told us", "560.11", "250.05", "150.03", "160.03", "Units cancelled: 152.4096 units at 1.0500 on 2028-04-03"]
        ]);
    }

    /// <summary>R20: a year of credits, with foreign tax that was lost.</summary>
    [Test]
    public void ANetTaxBelowZero_IsCredited()
    {
        var content = FundTaxStatementReport.Build(Sources(Notified(10.5m), Of(C, "C NZD", Applied(), AppliedFourthQuarter())), GeneratedAt);

        Lines(content, 0)[^2..].ShouldBe([("Net tax credited to you", "132.04 NZD"), ("How the tax was taken", "By issuing 126.0594 units.")]);
        Sentences(content).ShouldContain(
            "Foreign tax credits the fund could not use: 26.36 NZD. A fund cannot pay them out or carry them past the end of the tax year.");
        Headings(content).ShouldNotContain("- At each rate");
        Sentences(content).ShouldNotContain("Your rate changed in the year.");
    }

    /// <summary>R20: a rate of 0%. The columns of the tax are empty, and the credits are the Customer's own.</summary>
    [Test]
    public void AZeroRatedUnitHolder_ReturnsTheIncome()
    {
        var content = FundTaxStatementReport.Build(Sources(Notified(0m), Of(D, "D NZD", Applied(), AppliedFourthQuarter())), GeneratedAt);

        Sentences(content)[..4].ShouldBe([NoAdvice, Pie, NotTaxed, NotAForm]);
        Headings(content).ShouldBe(
        [
            "About this statement", "Your funds", "- Fund: North Balanced Fund (NBF)", "- Total for the year", "- Not taxed by the fund", "- Each quarter",
            "Your rate"
        ]);
        Lines(content, 0)[^1].ShouldBe(("How the tax was taken", "No unit was cancelled or issued."));
        Lines(content, 1).ShouldBe(
        [
            ("Taxable income", "1,166.12 NZD"), ("Foreign tax credits", "140.01 NZD"), ("Imputation credits", "88.01 NZD"), ("Other tax credits", "0.00 NZD"),
            ("RWT credits", "0.00 NZD")
        ]);
        content.Blocks.OfType<TradeConfirmationTable>().ShouldHaveSingleItem().Rows[0].ShouldBe(
            ["2027-12-29 to 2027-12-31", "366.00", "0 %, you told us", "", "", "", "", "Not taxed: your rate is 0%"]);
    }

    /// <summary>R20, R3: who left was taxed on nothing, whatever the line stores; the value of units that were left is a credit.</summary>
    [Test]
    public void AUnitHolderWhoLeft_IsToldWhatWasPaid()
    {
        var left = FundTaxStatementReport.Build(Sources(new InvestorRate(28m, InvestorRateBasis.NotNotified, null), Of(E, "E NZD", Applied())), GeneratedAt);

        Lines(left, 0).ShouldContain(("Tax before credits", "0.00 NZD"));
        Lines(left, 1)[^1].ShouldBe(("Paid to Inland Revenue as tax when you left", "0.00 NZD"));
        left.Blocks.OfType<TradeConfirmationTable>().ShouldHaveSingleItem().Rows.ShouldHaveSingleItem().ShouldBe(
            ["2027-12-29 to 2027-12-31", "840.00", "28 %, no rate on file", "", "", "", "", "Not taxed: you had left the fund"]);
        Sentences(left).ShouldNotContain(WhenYouLeft);
        string.Join('\n', Sentences(left)).ShouldNotContain("235.20");

        var residual = Applied(Quarter, [new(E, 5, Rate(28m, InvestorRateBasis.NotNotified), 840m, 0m, 0m, 0m)], new Dictionary<int, decimal> { [E] = 10m });
        var content = FundTaxStatementReport.Build(
            Sources(new InvestorRate(28m, InvestorRateBasis.NotNotified, null), Of(E, "E NZD", residual)), GeneratedAt);

        Sentences(content).ShouldContain(WhenYouLeft);
        Lines(content, 1)[^1].ShouldBe(("Paid to Inland Revenue as tax when you left", "10.42 NZD"));
        content.Blocks.OfType<TradeConfirmationTable>().Single().Rows.Single()[^1]
            .ShouldBe("Not taxed: you had left the fund: 10 units at 1.0420 on 2028-01-03");
    }

    [Test]
    public void ALoss_IsShownAsOne()
    {
        var loss = Applied(Quarter, [new(A, 1, Rate(28m), -800m, 0m, 0m, 0m)], UnitsWithE);

        var content = FundTaxStatementReport.Build(Sources(Notified(28m), Of(A, "A NZD", loss)), GeneratedAt);

        Lines(content, 0)[0].ShouldBe(("Tax loss", "800.00 NZD"));
        Lines(content, 0)[^2].ShouldBe(("Net tax credited to you", "224.00 NZD"));
        content.Blocks.OfType<TradeConfirmationTable>().Single().Rows.Single()[1].ShouldBe("-800.00");
    }

    /// <summary>R19: the fund is stated once for a Customer with two Accounts in it.</summary>
    [Test]
    public void TwoAccountsInOneFund_AreTwoBlocks()
    {
        var content = FundTaxStatementReport.Build(
            Sources(Notified(28m), Of(A, "Joint NZD", Applied()), Of(B, "Own NZD", Applied())), GeneratedAt);

        Sentences(content).Count(text => text == Pie).ShouldBe(1);
        Headings(content).Count(text => text == "- Fund: North Balanced Fund (NBF)").ShouldBe(2);
        Sentences(content).Where(text => text.StartsWith("Account:", StringComparison.Ordinal)).ShouldBe(["Account: Joint NZD", "Account: Own NZD"]);
    }

    /// <summary>R22: nothing attributed.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ACustomerWithNoSummary_GetsAStatementOfNothing(bool holdsUnits)
    {
        var content = FundTaxStatementReport.Build(Sources(Notified(28m)) with { HoldsUnits = holdsUnits }, GeneratedAt);

        Headings(content).ShouldBe(holdsUnits ? ["About this statement", "Your rate"] : ["About this statement"]);
        Sentences(content)[..3].ShouldBe([NoAdvice, NotAForm, "No income of a managed fund was attributed to you in this tax year."]);
        Sentences(content)[^2..].ShouldBe([Closing, Dates]);
        Sentences(content).Contains(YearlyAsk).ShouldBe(holdsUnits);
    }

    /// <summary>R19: the line of the IRD number.</summary>
    [TestCase("49098576", true, "IRD number: 049098576")]
    [TestCase(null, true, "IRD number: held by Demo Wealth Limited, not shown here")]
    [TestCase(null, false, "IRD number: not held by Demo Wealth Limited")]
    public void TheIrdNumber_IsInFull_WhenItIsStored(string? stored, bool held, string line) =>
        FundTaxStatementReport.Build(Bo() with { IrdNumber = IrdNumber.TryParse(stored), IrdNumberHeld = held }, GeneratedAt).Header[1].ShouldBe(line);

    /// <summary>R21: the sentence of the rate on file.</summary>
    [TestCase(InvestorRateBasis.NotNotified,
        "No rate is on file for you, so the fund uses 28%. Tell Demo Wealth Limited the rate that applies to you.")]
    [TestCase(InvestorRateBasis.NoIrdNumber,
        "Demo Wealth Limited does not hold your IRD number, so the fund uses 28%. Give Demo Wealth Limited your IRD number and tell it the rate that applies to you.")]
    [TestCase(InvestorRateBasis.NonResident, "Your tax residency on file is Overseas, so the fund uses 28%.")]
    public void TheRateOnFile_IsAskedForByItsBasis(InvestorRateBasis basis, string sentence) =>
        Sentences(FundTaxStatementReport.Build(Bo() with { Rate = new InvestorRate(28m, basis, null) }, GeneratedAt))[^4..]
            .ShouldBe([sentence, YearlyAsk, Closing, Dates]);

    [Test]
    public void AFirmWithNoDetails_IsNamedByItsTenant_AndAFundWithNoNumberSaysSo()
    {
        var sources = Bo();

        var content = FundTaxStatementReport.Build(
            sources with { FirmDetails = FirmDetails.None, Funds = [sources.Funds[0] with { FundIrdNumber = null }] }, GeneratedAt);

        content.FirmBlock.ShouldBe(["Demo Advisory"]);
        Sentences(content).ShouldContain("IRD number of the fund: not set");
        Sentences(content).ShouldContain("Check this against your own records. If it is not what you expect, tell Demo Advisory.");
    }

    /// <summary>R17: a summary that does not add up is a fault, and no refusal.</summary>
    [Test]
    public void ANetTaxThatIsNotTheTaxLessTheCredits_IsAFault()
    {
        var fund = Of(B, "B NZD", Applied());

        Should.Throw<InvalidOperationException>(() => FundTaxStatementReport.Build(
            Sources(Notified(28m), fund with { Summary = fund.Summary with { NetTax = 1m } }), GeneratedAt));
    }

    [Test]
    public void ThePdf_HasTheWords()
    {
        using var document = PdfDocument.Open(TradeConfirmationPdf.Render(FundTaxStatementReport.Build(Bo(), GeneratedAt)));

        var text = string.Concat(document.GetPages().SelectMany(page => page.Letters).Select(letter => letter.Value)).Replace(" ", "", StringComparison.Ordinal);
        foreach (var words in new[] { "FundTaxStatement", "IRDnumber:049098576", "Totalfortheyear", "2,915.38NZD", "Eachquarter", "Yourrate" })
            text.ShouldContain(words);
    }
}
