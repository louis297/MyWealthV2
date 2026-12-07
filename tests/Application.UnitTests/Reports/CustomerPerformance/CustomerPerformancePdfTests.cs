using MyWealthV2.Application.Reports;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using MyWealthV2.Application.Reports.CustomerPerformance;
using static MyWealthV2.Application.UnitTests.Reports.CustomerPerformance.PerformanceReportFixture;
using static MyWealthV2.Domain.UnitTests.Performance.CustomerExample;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerPerformance;

/// <summary>Performance-report §4.5, R29: the PDF of §1.1 read with PdfPig.</summary>
public class CustomerPerformancePdfTests
{
    private static List<string> Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();
    }

    /// <summary>The words of the first page, the left half and then the right half: the header and the summary are set in
    /// two columns.</summary>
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
    public void TheExample_HoldsTheHeaderAndTheNineSectionsInOrder()
    {
        var content = Build();

        var pdf = CustomerPerformancePdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        var text = string.Join('\n', Pages(pdf));
        text.ShouldContain("Performance Report");
        var halves = Halves(pdf);
        foreach (var line in content.Header)
            halves.ShouldContain(line);
        var places = content.Sections.Select(section => text.IndexOf(section.Title, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
        foreach (var figure in new[] { "2.4703 %", "2.5136 %", "2.4664 %", "2.5078 %", "1,501.58", "1,526.69", "47.25", "Old broker: held elsewhere." })
            text.ShouldContain(figure);
    }

    [Test]
    public void TheFirstPage_HoldsTheThreeCharts_WithTheirLabels()
    {
        var first = Pages(CustomerPerformancePdf.Render(Build()))[0];

        foreach (var label in new[]
                 {
                     "Value", "58K", "60K", "62K", "64K", "66K", "59,961.58", "58,460.00", "Incomplete day",
                     "Return since 2026-06-15, after advisory fees", "+2.47%", "-1%", "+3%",
                     "Return of each month, after advisory fees", "+1.05%", "+1.41%", "Jun 2026", "Jul", "+2.0%"
                 })
        {
            first.ShouldContain(label);
        }
    }

    [Test]
    public void EveryPage_HasTheFooter_WithTheStatusOfTheReport()
    {
        var pages = Pages(CustomerPerformancePdf.Render(Build()));

        pages.Count.ShouldBeGreaterThan(1);
        for (var page = 0; page < pages.Count; page++)
        {
            pages[page].ShouldContain("Ned North");
            pages[page].ShouldContain("Performance Report, 2026-06-15 to 2026-07-05");
            pages[page].ShouldContain($"Page {page + 1} of {pages.Count}");
            pages[page].ShouldEndWith("Approximate");
        }
    }

    [Test]
    public void ACompleteReport_SaysNoStatusInItsFooter_AndAnIncompleteOneSaysIncomplete()
    {
        var complete = Pages(CustomerPerformancePdf.Render(Build(Read(Jul(2), Jul(5)))));
        complete.ShouldNotBeEmpty();
        complete.ShouldAllBe(page => !page.EndsWith("Approximate", StringComparison.Ordinal) && !page.EndsWith("Incomplete", StringComparison.Ordinal));

        var incomplete = Pages(CustomerPerformancePdf.Render(Build(Read(Jun(15), Jun(29)))));
        incomplete.ShouldNotBeEmpty();
        incomplete.ShouldAllBe(page => page.EndsWith("Incomplete", StringComparison.Ordinal));
        incomplete[0].ShouldContain("No return is charted:");
    }
}
