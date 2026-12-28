using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;

/// <summary>Fund-tax-statements R19 to R21: a document of a Customer that is longer than a page.</summary>
public class TradeConfirmationPdfPagesTests
{
    private static IReadOnlyList<string> Pages(int linesBefore, params TradeConfirmationBlock[] blocks)
    {
        var content = new TradeConfirmationContent(
            ["Demo Advisory"], "Title", ["Customer: Bo Example"],
            [.. Enumerable.Range(1, linesBefore).Select(line => new TradeConfirmationText($"Line {line}")), .. blocks], "Bo Example", "Title", null);
        using var document = PdfDocument.Open(TradeConfirmationPdf.Render(content));
        return document.GetPages().Select(page => string.Concat(page.Letters.Select(letter => letter.Value)).Replace(" ", "", StringComparison.Ordinal)).ToList();
    }

    /// <summary>A heading is never the last line of a page, wherever the text before it ends.</summary>
    [Test]
    public void AHeading_IsOnThePageOfWhatItHeads()
    {
        var table = new TradeConfirmationTable(["Quarter", "Tax"], [["FirstRow", "1.00"], ["SecondRow", "2.00"]], [1f, 1f]);
        var lines = new TradeConfirmationLines([new TradeConfirmationLine("FirstLabel", "1.00"), new TradeConfirmationLine("SecondLabel", "2.00")]);
        var apart = new List<string>();
        for (var before = 28; before <= 44; before++)
        {
            foreach (var (first, block) in new (string, TradeConfirmationBlock)[]
                     {
                         ("FirstRow", table), ("FirstLabel", lines), ("OneSentence", new TradeConfirmationText("OneSentence"))
                     })
            {
                var pages = Pages(before, new TradeConfirmationHeading("Heading"), new TradeConfirmationSubheading("Subheading"), block);
                if (!pages.Any(page => page.Contains("HeadingSubheading", StringComparison.Ordinal) && page.Contains(first, StringComparison.Ordinal)))
                {
                    apart.Add($"{before} lines before {first}");
                }
            }
        }

        apart.ShouldBeEmpty();
    }
}
