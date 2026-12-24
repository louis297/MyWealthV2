using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.AdviceDocuments.AdviceDocumentFixture;

namespace MyWealthV2.Application.UnitTests.AdviceDocuments;

/// <summary>Advice-document §4.4: the PDF of §1.1, read with PdfPig.</summary>
public class AdviceDocumentPdfTests
{
    [Test]
    public void TheDocumentOfTheExample_IsPortraitPages_WithEveryPartInOrder_AndAFooterOnEach()
    {
        var content = Build();

        var pages = Pages(AdviceDocumentPdf.Render(content));

        pages.Count.ShouldBeGreaterThan(1);
        for (var page = 0; page < pages.Count; page++)
        {
            pages[page].ShouldEndWith($"Riley Chen Advice Document 0d3b7a51 Page {page + 1} of {pages.Count}");
        }

        var text = string.Join(' ', pages);
        var places = content.FirmBlock.Take(1).Append(content.Title).Append(content.Subject).Concat(content.Header)
            .Concat(content.Parts.Select(part => part.Heading))
            .Select(line => text.IndexOf(line, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        content.Parts.Select(part => text.IndexOf(part.Heading, StringComparison.Ordinal)).ShouldBeInOrder();
        text.ShouldContain("World Share Fund 80 %");
    }

    [Test]
    public void ALongText_RunsOverPages_AndANameInChineseCharactersIsPrinted()
    {
        const string name = "陈美玲";
        var sentence = "You will not need this money for 25 years, so a bad year has time to pass. ";
        var record = Record with { Recommendations = [Assign with { Reasons = string.Concat(Enumerable.Repeat(sentence, 120)) + "The end." }] };

        var pages = Pages(AdviceDocumentPdf.Render(Build(Sources with { Record = record, CustomerName = name })));

        var text = string.Join(' ', pages);
        text.ShouldContain("The end.");
        text.Replace(" ", "", StringComparison.Ordinal).ShouldContain($"For:{name}");
    }

    /// <summary>A person pastes a list from Word or a message with an emoji; a given record is never changed, so its document has
    /// to take the text as it is.</summary>
    [Test]
    public void ATextWithCharactersThatNoFontHas_IsPrintedWithTheRestOfItWhole()
    {
        const string reasons = "\uF0B7 You can wait. \U0001F642 \u2611 Fees are lower. \uAE40\uBBFC\uC900 agrees. The end.";
        var record = Record with { Recommendations = [Assign with { Reasons = reasons }] };

        var pages = Pages(Should.NotThrow(() => AdviceDocumentPdf.Render(Build(Sources with { Record = record }))));

        var text = string.Join(' ', pages);
        foreach (var part in new[] { "You can wait.", "Fees are lower.", "agrees. The end." })
        {
            text.ShouldContain(part);
        }
    }

    /// <summary>§4.4: a heading stands on the page of what it is over, wherever the text before it ends.</summary>
    [TestCaseSource(nameof(AfterTheHeadings))]
    public void AHeading_IsNeverLeftAloneAtTheFootOfAPage(AdviceDocumentBlock after)
    {
        var alone = new List<string>();
        for (var lines = 25; lines <= 50; lines++)
        {
            var before = Enumerable.Range(1, lines).Select(line => new AdviceDocumentText($"Before {line}."));
            var content = Build() with
            {
                Parts =
                [
                    new("Filler", [.. before, new AdviceDocumentHeading("Inside"), after]),
                    new("Partly", [new AdviceDocumentHeading("Second"), new AdviceDocumentLabel("Label"), after])
                ]
            };

            var pages = Pages(AdviceDocumentPdf.Render(content));

            alone.AddRange(pages.SelectMany((text, page) => new[] { "Inside", "Partly", "Second", "Label" }
                .Where(heading => text.Contains(heading, StringComparison.Ordinal)
                                  && !text[text.IndexOf(heading, StringComparison.Ordinal)..].Contains("Follows", StringComparison.Ordinal))
                .Select(heading => $"{heading} after {lines} lines, page {page + 1}")));
        }

        alone.ShouldBeEmpty();
    }

    private static IEnumerable<TestCaseData> AfterTheHeadings()
    {
        yield return new TestCaseData(new AdviceDocumentText("Follows.")).SetArgDisplayNames("a sentence");
        yield return new TestCaseData(new AdviceDocumentText(string.Concat(Enumerable.Repeat("Follows for some lines. ", 60))))
            .SetArgDisplayNames("a long text");
        yield return new TestCaseData(new AdviceDocumentTable(
                [new("Kind", 1), new("Amount", 1, Figures: true)],
                Enumerable.Range(1, 12).Select(row => (IReadOnlyList<string>)["Follows", $"{row}.00 NZD"]).ToList()))
            .SetArgDisplayNames("a table");
    }

    private static List<string> Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.GetPages().Select(page =>
        {
            (page.Width < page.Height).ShouldBeTrue();
            return string.Join(' ', page.GetWords().Select(word => word.Text));
        }).ToList();
    }
}
