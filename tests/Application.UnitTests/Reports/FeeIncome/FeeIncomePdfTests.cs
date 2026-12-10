using MyWealthV2.Application.Reports.FeeIncome;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.FeeIncome.FeeReportFixture;

namespace MyWealthV2.Application.UnitTests.Reports.FeeIncome;

/// <summary>Fee-income-report §4.11: the PDF of §1.1 read with PdfPig.</summary>
public class FeeIncomePdfTests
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

        var pdf = FeeIncomePdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        var text = string.Join('\n', Pages(pdf));
        text.ShouldContain("Fee Income Report");
        var halves = Halves(pdf);
        foreach (var line in content.Header)
            halves.ShouldContain(line);
        var places = content.Sections.Select(section => text.IndexOf(section.Title, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
        foreach (var figure in new[]
                 {
                     "Advisory fees collected 1,456.31", "Brokerage charged 76.25", "Fees taken in the period 1,532.56",
                     "Accrued for the days of the period 1,688.50", "Unpaid at the start (2026-06-30) 50.00", "Billed in the period 1,555.56",
                     "Collected in the period -1,456.31", "Waived in the period -50.00", "Unpaid at the end (2026-09-30) 100.00",
                     "NZD 1,380.00 50.00 1,280.00 1,180.00 50.00 100.00 55.00 1,235.00",
                     "2026-08 NZD 2 465.00 365.00 0.00 100.00",
                     "Ann Adviser 1 1,228.50 0.00 1,095.56 1,096.31 0.00 0.00 76.25 1,172.56",
                     "The firm 1,688.50 50.00 1,555.56 1,456.31 50.00 100.00 76.25 1,532.56",
                     "Bea Customer Ben Adviser 460.00 50.00 460.00 360.00 50.00 100.00 0.00 360.00",
                     "USD 164.00 12.50 176.50"
                 })
            text.ShouldContain(figure);
    }

    [Test]
    public void EveryPage_HasTheFooter()
    {
        var pages = Pages(FeeIncomePdf.Render(Build(Example with { NotAccruedAccounts = 1 })));

        pages.Count.ShouldBeGreaterThan(1);
        for (var i = 0; i < pages.Count; i++)
        {
            pages[i].ShouldContain("North Advisory");
            pages[i].ShouldContain("Fee Income Report, 2026-07-01 to 2026-09-30");
            pages[i].ShouldContain($"Page {i + 1} of {pages.Count}");
            pages[i].ShouldContain("Incomplete");
        }
    }
}
