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
