using MyWealthV2.Application.Reports.CustodianReconciliation;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation.CustodianReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation;

/// <summary>Custodian-reconciliation-report §4.4: the PDF of §1.1 read with PdfPig.</summary>
public class CustodianReconciliationPdfTests
{
    private static List<string> Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();
    }

    /// <summary>The words of the first page, the left half and then the right half: the header is set in two columns.</summary>
    private static string Halves(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var page = document.GetPage(1);
        var words = page.GetWords().ToList();
        var middle = page.Width / 2;
        return string.Join(' ', words.Where(word => word.BoundingBox.Left < middle).Select(word => word.Text)) + "\n"
               + string.Join(' ', words.Where(word => word.BoundingBox.Left >= middle).Select(word => word.Text));
    }

    [Test]
    public void TheExample_HoldsTheHeader_TheFiveSectionsInOrder_AndTheirRows()
    {
        var content = Build();

        var pdf = CustodianReconciliationPdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        var text = string.Join('\n', Pages(pdf));
        text.ShouldContain("Custodian Reconciliation Report");
        var halves = Halves(pdf);
        foreach (var line in content.Header)
            halves.ShouldContain(line);
        var places = CustodianReconciliationReportTests.SectionTitles
            .Select(title => text.IndexOf(title, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
        foreach (var row in new[]
                 {
                     "Instruments with a break 1", "Custodian feed Read 2026-11-24 01:59 UTC",
                     "VTI Vanguard Total Stock Market ETF 0 1200 -1200 -1200",
                     "BETA.SIM Beta Simulated 50 60 -10 -10",
                     "ACME.SIM Acme Simulated 100 100",
                     "It does not say that the custodian's own records are right."
                 })
            text.ShouldContain(row);
    }

    /// <summary>R12: the line of a run that is not of the day stands under the header.</summary>
    [Test]
    public void TheLineOfARunNotOfTheDay_StandsUnderTheHeader()
    {
        var content = Build(generatedAt: GeneratedAt.AddDays(1));

        var text = Pages(CustodianReconciliationPdf.Render(content))[0];

        var line = text.IndexOf("No reconciliation of this account was run on 2026-11-25. This is the newest run.", StringComparison.Ordinal);
        line.ShouldBeGreaterThan(text.IndexOf("Times are UTC.", StringComparison.Ordinal));
        line.ShouldBeLessThan(text.IndexOf("1. Summary", StringComparison.Ordinal));
    }

    [Test]
    public void ARunOf120Lines_HasEveryLine_AndTheFooterOnEveryPage()
    {
        var lines = Enumerable.Range(1, 120)
            .Select(i => Line($"S{i:000}", $"Stock {i}", i, i, "Agreed"))
            .ToList();

        var pages = Pages(CustodianReconciliationPdf.Render(Build(With(Example, lines: lines))));

        pages.Count.ShouldBeGreaterThan(1);
        var text = string.Join('\n', pages);
        foreach (var i in Enumerable.Range(1, 120))
            text.ShouldContain($"S{i:000} Stock {i} {i} {i}");
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].ShouldContain("Demo Advisory");
            pages[i].ShouldContain("Custodian Reconciliation Report, SIM-DEMO-CUSTODY-USD, run of 2026-11-24 02:00 UTC");
            pages[i].ShouldContain($"Page {i + 1} of {pages.Count}");
        }
    }

    [Test]
    public void AnInstrumentNameInChineseCharacters_IsPrinted()
    {
        var content = Build(With(Example, lines: [Line("600519.SS", "贵州茅台", 10m, 10m, "Agreed")]));

        using var document = PdfDocument.Open(Should.NotThrow(() => CustodianReconciliationPdf.Render(content)));
        string.Concat(document.GetPages().Select(page => page.Text)).Replace(" ", "", StringComparison.Ordinal).ShouldContain("贵州茅台");
    }
}
