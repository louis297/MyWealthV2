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

    /// <summary>§11, "Found on the page": a title or an account heading stands on the page of what it is over, wherever the
    /// text before it ends.</summary>
    [TestCaseSource(nameof(AfterTheHeadings))]
    public void AHeading_IsNeverLeftAloneAtTheFootOfAPage(StatementBlock after)
    {
        var alone = new List<string>();
        for (var lines = 15; lines <= 45; lines++)
        {
            var before = Enumerable.Range(1, lines).Select(line => new StatementText($"Before {line}."));
            var content = Build() with
            {
                Sections =
                [
                    new("Filler", [.. before, new StatementText("Inside", Heading: true), after]),
                    new("Plainly", [after]),
                    new("Partly", [new StatementText("Second", Heading: true), after])
                ]
            };

            var pages = Pages(CustomerStatementPdf.Render(content));

            alone.AddRange(pages.SelectMany((text, page) => new[] { "Inside", "Plainly", "Partly", "Second" }
                .Where(heading => text.Contains(heading, StringComparison.Ordinal)
                                  && !text[text.IndexOf(heading, StringComparison.Ordinal)..].Contains("Follows", StringComparison.Ordinal))
                .Select(heading => $"{heading} after {lines} lines, page {page + 1}")));
        }

        alone.ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> AfterTheHeadings()
    {
        yield return new TestCaseData(new StatementText("Follows.")).SetArgDisplayNames("a sentence");
        yield return new TestCaseData(new StatementTable(
                ["Date", "Amount"], Enumerable.Range(1, 12).Select(row => (IReadOnlyList<string>)["Follows", $"{row}.00"]).ToList()))
            .SetArgDisplayNames("a table");
        yield return new TestCaseData(new StatementTable(
                ["What", "Amount"],
                Enumerable.Range(1, 6).Select(row => (IReadOnlyList<string>)["Follows\nsecond line\nthird line\nfourth line", $"{row}.00"]).ToList()))
            .SetArgDisplayNames("a table with rows of four lines");
    }
}
