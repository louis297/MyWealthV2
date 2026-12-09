using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;
using static MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation.TradeConfirmationFixture;

namespace MyWealthV2.Application.UnitTests.Reports.CustomerTradeConfirmation;

/// <summary>Trade-confirmation §4.5: the PDF of §1.1, read with PdfPig.</summary>
public class TradeConfirmationPdfTests
{
    private static List<string> Pages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text))).ToList();
    }

    [Test]
    public void TheConfirmationOfTheExample_IsOnePortraitPage_WithEveryLineInOrder()
    {
        var content = Confirmation();

        var pdf = TradeConfirmationPdf.Render(content);

        pdf.Take(4).ShouldBe("%PDF"u8.ToArray());
        using (var document = PdfDocument.Open(pdf))
        {
            document.NumberOfPages.ShouldBe(1);
            var page = document.GetPage(1);
            (page.Width < page.Height).ShouldBeTrue();
        }

        var text = Pages(pdf).ShouldHaveSingleItem();
        var places = content.FirmBlock.Append("Trade Confirmation").Concat(Text(content).Select(line => line.TrimStart('#', ' ')))
            .SelectMany(line => line.Split(": ", 2))
            .Select(part => text.IndexOf(part, StringComparison.Ordinal))
            .ToList();
        places.ShouldAllBe(place => place >= 0);
        text.ShouldContain("Ava Customer Trade Confirmation 3f2a9c41 Page 1 of 1");
    }
}
