using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.FundTaxReturn;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundTaxFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.FundTaxReturn;

/// <summary>Fund-tax-statements R41 (docs/features/fund-tax-statements.md): the words and the figures of a Fund Tax Return Report, on
/// §1.1.</summary>
public class FundTaxReturnContentTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2028, 5, 10, 1, 30, 0, TimeSpan.Zero);

    private static FundTaxReturnQuarter Row(
        FundTaxQuarter quarter, IReadOnlyList<FundIncome> incomes, IReadOnlyDictionary<int, decimal> units, decimal assets = 840_102.36m) =>
        new(quarter, QuarterReturnFigures.From(quarter, incomes, [.. incomes.Select(income => FundAttribution.From(income, units, RunId, At))], assets));

    private static FundTaxReturnSources Sources(params FundTaxReturnQuarter[] quarters) => new(
        ["Demo Wealth Limited", "1 Example Street"], "North Balanced Fund", "NBF", "NZD", IrdNumber.TryParse("49091850"), Wednesday,
        FundTaxYear.Of([.. quarters.Select(row => row.Quarter)]), quarters, 2, []);

    private static FundTaxReturnSources TheYear() => Sources(
        Row(Applied(), IncomesOfTheThirdQuarter(), UnitsWithE, 833_741.18m),
        Row(AppliedFourthQuarter(), IncomesOfTheFourthQuarter(), UnitsAfterTheThirdQuarter));

    private static List<string> Texts(PerformanceSection section) => section.Blocks.OfType<PerformanceText>().Select(block => block.Text).ToList();

    private static List<PerformanceTable> Tables(PerformanceSection section) => section.Blocks.OfType<PerformanceTable>().ToList();

    /// <summary>R41: fund-tax R29 lets a payment settle a part of a quarter, and the quarter then waits for the rest.</summary>
    [Test]
    public void AQuarterThatIsPaidInPart_SaysWhatIsOutstanding()
    {
        var quarter = Applied();
        quarter.Settle(100m, GeneratedAt);

        var content = FundTaxReturnReport.Build(Sources(Row(quarter, IncomesOfTheThirdQuarter(), UnitsWithE, 833_741.18m)), GeneratedAt);

        Texts(content.Sections[0])[4].ShouldBe("Payment: recorded in part, 20.53 outstanding");
    }

    [Test]
    public void AFinalYear_IsPrintedByQuarterAndAsAYear()
    {
        var content = FundTaxReturnReport.Build(TheYear(), GeneratedAt);

        content.Header.ShouldBe(
        [
            "Fund: North Balanced Fund (NBF), NZD", "IRD number of the fund: 049091850", "Stated to be a multi-rate PIE from: 2027-12-29",
            "Tax year: 2028 (1 April 2027 to 31 March 2028)", "Status: Final", "Generated: 2028-05-10 01:30 (UTC)"
        ]);
        content.FooterTitle.ShouldBe("Fund Tax Return Report, North Balanced Fund, 2028");
        content.Sections.Select(section => section.Title)
            .ShouldBe(["1. Each quarter", "2. The year", "3. Files made", "4. What to know about these figures"]);
        Texts(content.Sections[0])[..6].ShouldBe(
        [
            "2027-12-29 to 2027-12-31", "Applied on the pricing day 2028-01-03, at a price of 1.0420.", "Tax payable of the quarter: 120.53",
            "Payment due on: 2028-01-31", "Payment: not recorded",
            "Lines: units cancelled 1, units issued 2, nothing to adjust 0, not taxed at a rate of 0% 1, had left the fund 1."
        ]);
        Texts(content.Sections[0]).Count.ShouldBe(12);
        var quarters = Tables(content.Sections[0]);
        quarters.Count.ShouldBe(2);
        quarters[0].Columns.ShouldBe(["Position", "Element of Inland Revenue", "Figure (NZD)"]);
        quarters[0].Rows.Select(row => (row[0], row[2])).ShouldBe(
        [
            ("5", "2027-12-31"), ("6", "833,741.18"), ("7", "5,410.03"), ("8", "910.03"), ("9", "4,500.00"), ("11", "4,500.00"), ("16", "4,500.00"),
            ("17", "0.00"), ("18", "0.00"), ("19", "840.00"), ("21", "4,500.00"), ("22", "0.00"), ("23", "1,206.00"), ("24", "0.00"), ("25", "549.00"),
            ("26", "0.00"), ("27", "915.00"), ("28", "0.00"), ("29", "1,830.00"), ("30", "0.00"), ("31", "120.53"), ("32", "0.00"), ("33", "120.53"),
            ("34", "357.65"), ("36", "252.00"), ("10, 12 to 15, 20, 35, 37", "0.00")
        ]);
        quarters[0].Rows[8][1].ShouldBe("Income/loss not attributed taxed at top PIR");
        quarters[1].Rows.Single(row => row[0] == "33")[2].ShouldBe("389.90");
        var year = Tables(content.Sections[1]);
        year[0].Rows.Select(row => (row[0], row[2])).ShouldBe(
        [
            ("5", "2028-03-31"), ("6", "5"), ("7", "12,500.00"), ("8", "2,025.62"), ("9", "510.43"), ("10", "915.00"), ("11", "-9.87"), ("12", "170.00"),
            ("13", "2,006.12"), ("14", "140.01"), ("16", "158.01"), ("18", "0.00"), ("15, 17", "0.00")
        ]);
        year[1].Rows.ShouldBe([["28 %", "2"], ["10.5 %", "1"], ["0 %", "2"]]);
        Texts(content.Sections[1]).ShouldBe(["Unit holders with no IRD number stored: 2"]);
        Texts(content.Sections[2]).ShouldBe(["No file was made for this tax year."]);
        Texts(content.Sections[3]).ShouldBe(
        [
            "Every figure is a sum of the tax lines and of the income that the platform stored for this fund. The names and the positions are those of Inland Revenue's layout for a PIE return, version 1.4 of February 2026.",
            "A unit holder who left the fund in a quarter is counted at 0% for that quarter, with the income and the credits as their own.",
            "Amounts are rounded to the cent line by line. Position 11 of a quarter is rounded from the income of the fund, and positions 16 to 18 from its unit holders, so the two can differ by a few cents.",
            "Days are UTC dates.",
            "The platform files nothing and pays nothing. That a file was made does not say that it was filed."
        ]);
    }

    [Test]
    public void AYearInProgress_SaysSo()
    {
        var content = FundTaxReturnReport.Build(
            Sources(Row(Applied(), IncomesOfTheThirdQuarter(), UnitsWithE)) with { FundIrdNumber = null }, GeneratedAt);

        content.Header[1].ShouldBe("IRD number of the fund: not set");
        content.Header[4].ShouldBe("Status: Through 2027-12-31. The year is not final.");
        Texts(content.Sections[1]).ShouldBe(["The year is not final. A quarter of tax year 2028 is not applied yet."]);
        Tables(content.Sections[1]).ShouldBeEmpty();
    }

    /// <summary>R29, R31, R41: what a quarter says when a day left something out, or was the income of nobody.</summary>
    [Test]
    public void AQuarterThatWasReleased_AndIncomeOfNobody_AreSaid()
    {
        var released = Applied(Quarter, Inputs(), UnitsWithE, complete: false);
        IReadOnlyList<FundIncome> incomes = [Income(Wednesday, 4_500m, complete: false), Income(Friday, 100m)];
        var nobody = new FundTaxReturnQuarter(released, QuarterReturnFigures.From(
            released, incomes,
            [FundAttribution.From(incomes[0], UnitsWithE, RunId, At), FundAttribution.From(incomes[1], new Dictionary<int, decimal>(), RunId, At)], 1m));

        var texts = Texts(FundTaxReturnReport.Build(Sources(nobody), GeneratedAt).Sections[0]);

        texts[^2..].ShouldBe(
        [
            "Position 18 is not 0.00: 100.00 of the income of this quarter was attributed to nobody. The platform worked out no tax on it.",
            "This quarter was held and released: 1 of its days were not complete. Released."
        ]);
    }

    [Test]
    public void TheFilesMade_AreListed()
    {
        var hash = Enumerable.Range(0, 32).Select(value => (byte)(value + 160)).ToArray();
        var file = InlandRevenueFile.Record(
            7, 3, InlandRevenueFileKind.InvestorCertificates, 2028, null, new DateOnly(2028, 3, 31), 5, 2, hash, 41, "Tess Admin",
            new DateTimeOffset(2028, 5, 10, 1, 2, 3, TimeSpan.Zero));
        var quarter = InlandRevenueFile.Record(
            7, 3, InlandRevenueFileKind.PeriodicReturn, 2028, 9, Friday, 1, 0, hash, 41, "Tess Admin", new DateTimeOffset(2028, 1, 20, 2, 0, 0, TimeSpan.Zero));

        var table = Tables(FundTaxReturnReport.Build(TheYear() with { Files = [quarter, file] }, GeneratedAt).Sections[2]).ShouldHaveSingleItem();

        table.Columns.ShouldBe(["File", "Period end", "Lines", "Made by", "Made at (UTC)", "SHA-256"]);
        table.Rows.ShouldBe(
        [
            ["Periodic return", "2027-12-31", "1", "Tess Admin", "2028-01-20 02:00", "a0a1a2a3a4a5"],
            ["Investor certificates", "2028-03-31", "5", "Tess Admin", "2028-05-10 01:02", "a0a1a2a3a4a5"]
        ]);
    }

    /// <summary>R41: what does not add up is a fault, and no refusal.</summary>
    [Test]
    public void AYearThatIsNotTheSumOfItsQuarters_IsAFault()
    {
        var year = TheYear();

        Should.Throw<InvalidOperationException>(() => FundTaxReturnReport.Build(year with { Quarters = [year.Quarters[0]] }, GeneratedAt));
    }

    [Test]
    public void ThePdf_HasTheFigures()
    {
        using var document = PdfDocument.Open(FundTaxReturnReportGenerator.Render(FundTaxReturnReport.Build(TheYear(), GeneratedAt)));

        var text = string.Concat(document.GetPages().SelectMany(page => page.Letters).Select(letter => letter.Value)).Replace(" ", "", StringComparison.Ordinal);
        foreach (var words in new[] { "FundTaxReturnReport", "1.Eachquarter", "5,410.03", "2.Theyear", "12,500.00", "3.Filesmade" })
            text.ShouldContain(words);
    }
}
