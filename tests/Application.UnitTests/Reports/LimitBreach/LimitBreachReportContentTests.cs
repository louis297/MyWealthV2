using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.LimitBreach;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.UnitTests.ManagedFunds;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Domain.UnitTests.ManagedFunds.FundLimitFixtures;

namespace MyWealthV2.Application.UnitTests.Reports.LimitBreach;

/// <summary>Fund-limits R29, R30 (docs/features/fund-limits.md): the words of a Limit Breach Report, on the breach of §1.1.</summary>
public class LimitBreachReportContentTests
{
    private const string By = "Alex Admin";
    private static readonly DateOnly QuarterEnd = new(2028, 6, 30);
    private static readonly DateTimeOffset MadeAt = new(2028, 7, 3, 2, 40, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2028, 7, 3);

    /// <summary>The breach of §1.1: from 8 May, and to 11 May once it has ended.</summary>
    private static FundLimitBreach Shares(bool ended = true)
    {
        var breach = FundLimitBreach.Follow(Check(), [], NetAssetValue, At).Opened.ShouldHaveSingleItem();
        foreach (var (day, koru) in new[] { (9, 442_500m), (10, 447_000m), (11, 444_000m) })
        {
            FundLimitBreach.Follow(Check(new DateOnly(2028, 5, day), Mix(koru)), [breach], NetAssetValue, At);
        }

        if (ended)
        {
            FundLimitBreach.Follow(Check(new DateOnly(2028, 5, 12), Mix(414_400m, 129_600m)), [breach], NetAssetValue, At);
        }

        return breach;
    }

    private static FundLimitBreach Said(FundLimitBreach breach, LimitBreachStatement? with = null)
    {
        breach.Assess(
            with ?? new LimitBreachStatement(
                LimitBreachOutcome.Material, new DateOnly(2028, 5, 10), "KORU rose by 3.5% in four days.",
                "The fund was above its range for Australasian equities for four days.", "2,000 KORU shares were sold on 12 May."),
            41, By, Today, MadeAt);
        return breach;
    }

    private static FundLimitBreach Recorded() => FundLimitBreach.Record(
        Fund, FundLimitGroup.InvestmentPolicy, "Single issuer above 20%", "KORU was 21% of the assets.", new DateOnly(2028, 6, 1), null, 41, By, Today, MadeAt);

    private static LimitBreachReportSources Sources(params FundLimitBreach[] breaches) => new(
        ["Demo Wealth Limited", "1 Example Street"], "North Balanced Fund", "NBF", "Demo Wealth Investment Funds", "NZD", QuarterEnd, breaches,
        DaysNotChecked: 0, HasRanges: true, HasTaxSettings: false);

    private static LimitBreachReportContent Build(LimitBreachReportSources sources) => LimitBreachReport.Build(sources, MadeAt);

    private static List<string> Texts(LimitBreachReportContent content, int section) =>
        [.. content.Sections[section].Blocks.OfType<PerformanceText>().Select(block => block.Text)];

    private static List<PerformanceTable> Tables(LimitBreachReportContent content, int section) =>
        [.. content.Sections[section].Blocks.OfType<PerformanceTable>()];

    /// <summary>§1.1: the nine rows in the order of regulation 96(2).</summary>
    [Test]
    public void TheMaterialBreach_IsPrintedInTheOrderOfTheRegulation()
    {
        var content = Build(Sources(Said(Shares())));

        (content.Title, content.FirmName, content.FooterTitle).ShouldBe(
            ("Limit Breach Report", "Demo Wealth Limited", "Limit Breach Report, North Balanced Fund, 30 June 2028"));
        content.FirmBlock.ShouldBe(["Demo Wealth Limited", "1 Example Street"]);
        content.Header.ShouldBe(
            ["North Balanced Fund (NBF)", "Scheme: Demo Wealth Investment Funds", "For the quarter ended 30 June 2028", "Made on 3 July 2028 (UTC)"]);
        content.Sections.Select(section => section.Title)
            .ShouldBe(["Breaches assessed as material", "Other breaches of a limit in the quarter", "Notes"]);
        Texts(content, 0).ShouldBe(
        [
            "Demo Wealth Limited assessed 1 breach of a limit of the investment policy of North Balanced Fund, on days of the quarter ended 30 June 2028, as material."
        ]);
        Tables(content, 0).ShouldHaveSingleItem().Rows.ShouldBe(
        [
            ["Date the manager became aware", "10 May 2028"],
            ["Scheme and fund", "Demo Wealth Investment Funds; North Balanced Fund"],
            [
                "Nature and cause",
                "Australasian equities: 50.19% of the assets on 8 May 2028, above the range of 35% to 50%; furthest from the range at 50.70%. KORU rose by 3.5% in four days."
            ],
            ["Net asset value on 8 May 2028", "871,159.75 NZD\nScheme as a whole: not held"],
            ["Why the breach is material", "The fund was above its range for Australasian equities for four days."],
            ["First occurred and how long", "8 May 2028; continued for 4 days, to 11 May 2028"],
            ["Steps to correct", "2,000 KORU shares were sold on 12 May."],
            ["Steps against a recurrence", "Not stated"],
            ["Time frame for steps not yet taken", "Not stated"]
        ]);
        Texts(content, 1).ShouldBe(["None"]);
        Texts(content, 2).ShouldBe(
        [
            "The ranges of North Balanced Fund are checked for each day against the value of its assets that was stored for that day. A day is checked two days after it at the earliest.",
            "Periods are counted in calendar days.", "The system that made this document does not hold the net asset value of the scheme as a whole."
        ]);
    }

    [Test]
    public void AnOpenBreach_IsNotCorrectedYet_AndAReportedOneSaysSo()
    {
        var statement = new LimitBreachStatement(
            LimitBreachOutcome.Material, new DateOnly(2028, 5, 10), "A cause.", "A reason.", ReportedOn: new DateOnly(2028, 5, 15));

        var content = Build(Sources(Said(Shares(ended: false), statement)) with { SchemeName = null });

        content.Header.ShouldContain("Scheme: Not stated");
        var rows = Tables(content, 0).ShouldHaveSingleItem().Rows;
        rows[1][1].ShouldBe("Not stated; North Balanced Fund");
        rows[5][1].ShouldBe("8 May 2028; not corrected when this report was made");
        rows[6][1].ShouldBe("Not stated");
        Texts(content, 0)[^1].ShouldBe("Reported on 15 May 2028.");
    }

    [Test]
    public void TheOtherBreaches_AreInATable()
    {
        var notMaterial = Said(Shares(), new LimitBreachStatement(LimitBreachOutcome.NotMaterial, new DateOnly(2028, 5, 10), "A cause.", "Four days, and less than 1%."));

        var content = Build(Sources(notMaterial, Recorded()));

        Texts(content, 0).ShouldBe(
        [
            "Demo Wealth Limited assessed no breach of a limit of the investment policy of North Balanced Fund, on days of the quarter ended 30 June 2028, as material."
        ]);
        Tables(content, 0).ShouldBeEmpty();
        var table = Tables(content, 1).ShouldHaveSingleItem();
        table.Columns.ShouldBe(["Limit", "First day", "Last day", "Days", "Assessment"]);
        table.Rows.ShouldBe(
        [
            [
                "Australasian equities: 50.19% of the assets on 8 May 2028, above the range of 35% to 50%; furthest from the range at 50.70%", "8 May 2028",
                "11 May 2028", "4", "Not material: Four days, and less than 1%."
            ],
            ["Single issuer above 20% (recorded): KORU was 21% of the assets.", "1 June 2028", "Open", "33", "Not assessed"]
        ]);
        Texts(content, 2).Skip(2).ShouldBe(
        [
            "A breach marked \"recorded\" was entered by Demo Wealth Limited. The system did not measure it.", "1 breach of the quarter has no assessment yet."
        ]);
    }

    /// <summary>R29: a recorded breach that is material has no measure, and no net asset value when none was stored.</summary>
    [Test]
    public void ARecordedMaterialBreach_SaysWhatThePersonWrote()
    {
        var statement = new LimitBreachStatement(
            LimitBreachOutcome.Material, new DateOnly(2028, 6, 2), "KORU rose.", "Above the limit.", "Shares were sold.", "A weekly review.", "By 31 July 2028.");

        var content = Build(Sources(Said(Recorded(), statement), Said(Shares())));

        Tables(content, 0).Count.ShouldBe(2);
        var rows = Tables(content, 0)[0].Rows;
        rows[2][1].ShouldBe("Single issuer above 20% (recorded): KORU was 21% of the assets. KORU rose.");
        rows[3].ShouldBe(["Net asset value on 1 June 2028", "Not available\nScheme as a whole: not held"]);
        rows.TakeLast(3).Select(row => row[1]).ShouldBe(["Shares were sold.", "A weekly review.", "By 31 July 2028."]);
        Texts(content, 0).ShouldContain(text => text.Contains("assessed 2 breaches of a limit"));
    }

    /// <summary>R30: every note, in its order.</summary>
    [Test]
    public void TheNotes_AreThoseThatApply()
    {
        Texts(Build(Sources() with { DaysNotChecked = 1, HasRanges = false, HasTaxSettings = true }), 2).Skip(2).ShouldBe(
        [
            "On 1 day of the quarter a range could not be checked, because the value of the fund left an asset out.",
            "Demo Wealth Limited stated no range for North Balanced Fund in the quarter. Nothing was measured.",
            "This report is about the limits of the investment policy of North Balanced Fund. What a portfolio investment entity (PIE) must meet is not part of it."
        ]);
        Texts(Build(Sources(Shares(), Recorded()) with { DaysNotChecked = 3 }), 2).TakeLast(2).ShouldBe(
        [
            "2 breaches of the quarter have no assessment yet.",
            "On 3 days of the quarter a range could not be checked, because the value of the fund left an asset out."
        ]);
    }

    [Test]
    public void ThePdf_HasTheWordsOfTheContent()
    {
        var content = Build(Sources(Said(Shares()), Recorded()));

        using var document = PdfDocument.Open(LimitBreachPdf.Render(content));

        var text = string.Join(' ', document.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text));
        foreach (var words in content.Header.Concat(["Limit Breach Report", "Demo Wealth Limited", "Why the breach is material", "Not assessed", "Notes"]))
        {
            text.ShouldContain(words);
        }

        text.ShouldNotContain(By);
        document.GetPages().ShouldAllBe(page => page.Width > page.Height);
    }

    /// <summary>However many breaches stand before it, a heading is on the page of what it is of.</summary>
    [Test]
    public void AHeading_IsNeverTheLastLineOfAPage()
    {
        var shares = Said(Shares());
        for (var count = 0; count <= 30; count++)
        {
            using var document = PdfDocument.Open(LimitBreachPdf.Render(Build(Sources([shares, .. Enumerable.Range(0, count).Select(_ => Recorded())]))));
            var pages = document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();

            pages.Where(page => page.Contains("Notes")).ShouldHaveSingleItem().ShouldContain("Notes The ranges of North Balanced Fund", customMessage: $"{count}");
            pages.Where(page => page.Contains("Other breaches of a limit in the quarter")).ShouldHaveSingleItem().ShouldContain(count == 0 ? "None" : "Not assessed", customMessage: $"{count}");
        }
    }
}
