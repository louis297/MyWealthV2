using MyWealthV2.Application.Reports.CustomerStatement;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.CustomerStatement.StatementFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerStatement;

/// <summary>Customer-statement §4.4: the PDF of §1.1 read with PdfPig.</summary>
public class CustomerStatementPdfTests
{
    private static List<string> Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();
    }

    [Test]
    public void TheExample_HoldsTheFirmBlockTheHeaderAndTheSevenSectionsInOrder()
    {
        var content = Build();

        var pdf = CustomerStatementPdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        var text = string.Join('\n', Pages(pdf));
        foreach (var line in content.FirmBlock.Append("Customer Statement").Concat(content.Header))
        {
            text.ShouldContain(line);
        }

        var places = content.Sections.Select(section => text.IndexOf(section.Title, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
    }

    [Test]
    public void TheExample_HoldsTheSixLinesTheBalancesAndTheFees()
    {
        var text = string.Join('\n', Pages(CustomerStatementPdf.Render(Build())));

        foreach (var words in new[]
                 {
                     "Value at the start 0.00", "Paid in 63,460.00", "Paid out -5,000.00", "Investment result before advisory fees 1,526.69",
                     "Advisory fees -25.11", "Value at the end (2026-07-05) 59,961.58", "Opening balance Opened 2026-06-15 0.00",
                     "Closing balance (2026-07-05) 17,952.25", "Closing balance (2026-07-05) 4,345.76", "Advisory fees 25.11", "Brokerage 47.25",
                     "Total fees 72.36"
                 })
        {
            text.ShouldContain(words);
        }
    }

    [Test]
    public void EveryPage_HasTheFooter()
    {
        var pages = Pages(CustomerStatementPdf.Render(Build()));

        pages.Count.ShouldBeGreaterThan(1);
        for (var number = 1; number <= pages.Count; number++)
        {
            pages[number - 1].ShouldContain("Ned North");
            pages[number - 1].ShouldContain("Customer Statement, 2026-06-15 to 2026-07-05");
            pages[number - 1].ShouldContain($"Page {number} of {pages.Count}");
        }
    }
}
