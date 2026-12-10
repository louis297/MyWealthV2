using MyWealthV2.Application.Reports.FundsUnderManagement;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement.FundsReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.FundsUnderManagement;

/// <summary>Funds-under-management-report §4.11: the PDF of §1.1 read with PdfPig.</summary>
public class FundsUnderManagementPdfTests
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
    public void TheExample_HoldsTheHeader_TheSevenSectionsInOrder_AndTheirFigures()
    {
        var content = Build();

        var pdf = FundsUnderManagementPdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        var text = string.Join('\n', Pages(pdf));
        text.ShouldContain("Funds Under Management Report");
        var halves = Halves(pdf);
        foreach (var line in content.Header)
            halves.ShouldContain(line);
        var places = content.Sections.Select(section => text.IndexOf(section.Title, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
        foreach (var figure in new[]
                 {
                     "Funds under management at the start (2026-06-14) 25,000.00", "Paid in 63,460.00", "Paid out -7,000.00",
                     "Investment result before advisory fees 1,947.09", "Advisory fees -35.51", "Funds under management at the end (2026-07-05) 83,371.58",
                     "USD 0.00 2,000.00 0.00 +9,860.00 290.00 4.24 12,145.76 1.738 (2026-07-03) 21,109.33",
                     "Ben Adviser 1 → 1 1 → 1 25,000.00 0.00 2,000.00 420.40 10.40 23,410.00",
                     "The firm 1 → 2 1 → 3 25,000.00 63,460.00 7,000.00 1,947.09 35.51 83,371.58"
                 })
            text.ShouldContain(figure);
    }

    [Test]
    public void EveryPage_HasTheFooter_AndTheFirstPageTheChart()
    {
        var pages = Pages(FundsUnderManagementPdf.Render(Build()));

        pages.Count.ShouldBeGreaterThan(1);
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].ShouldContain("North Advisory");
            pages[i].ShouldContain("Funds Under Management Report, 2026-06-15 to 2026-07-05");
            pages[i].ShouldContain($"Page {i + 1} of {pages.Count}");
            pages[i].ShouldNotContain("Incomplete Page");
        }

        foreach (var label in new[] { "Funds under management", "Start value plus net money in", "81,460.00", "Incomplete day" })
            pages[0].ShouldContain(label);
    }
}
