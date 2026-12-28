using System.Xml.Linq;
using MyWealthV2.Application.Reports.Charts;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports.Charts;

/// <summary>Fund-update R39 (docs/features/fund-update.md): the scale of the risk indicator, read as XML.</summary>
public class ReportChartRiskScaleTests
{
    private const string Ink = "#111827";
    private const string Ground = "#FFFFFF";

    private static XElement Svg(int? category) => ChartSvg.Parse(ReportChart.RiskScale(480, category));

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    [TestCase(7)]
    public void TheBoxOfTheCategory_IsFilled(int category)
    {
        var svg = Svg(category);

        var filled = svg.Of("rect", "risk-box-filled").ShouldHaveSingleItem();
        filled.Text("fill").ShouldBe(Ink);
        svg.Of("rect", "risk-box").Count.ShouldBe(6);
        svg.Of("rect", "risk-box").ShouldAllBe(box => box.Text("fill") == "none");
        svg.Of("rect", "risk-box").Count(box => box.Number("x") < filled.Number("x")).ShouldBe(category - 1);
        svg.Of("text", "risk-number").Select(text => (text.Value, text.Text("fill")))
            .ShouldBe(Enumerable.Range(1, 7).Select(number => ($"{number}", (string?)(number == category ? Ground : Ink))));
    }

    [Test]
    public void WithoutACategory_NoBoxIsFilled()
    {
        var svg = Svg(null);

        svg.Of("rect", "risk-box-filled").ShouldBeEmpty();
        svg.Of("rect", "risk-box").Count.ShouldBe(7);
        svg.Of("text", "risk-number").ShouldAllBe(text => text.Text("fill") == Ink);
    }

    /// <summary>R39: equal boxes in a row that does not leave the drawing, with the words at the ends above and under it.</summary>
    [Test]
    public void TheRow_HasItsWordsAtTheEnds()
    {
        var svg = Svg(4);
        var boxes = svg.Descendants(ChartSvg.Ns + "rect").Where(box => box.Text("class")!.StartsWith("risk-box", StringComparison.Ordinal)).ToList();

        boxes.Select(box => box.Number("width")).Distinct().ShouldHaveSingleItem();
        boxes.Zip(boxes.Skip(1), (a, b) => b.Number("x") - a.Number("x") - a.Number("width")).ShouldAllBe(gap => Math.Abs(gap - 3) < 0.02);
        (boxes[0].Number("x") >= 0, boxes[^1].Number("x") + boxes[^1].Number("width") <= 480).ShouldBe((true, true));
        var texts = svg.Of("text", "risk-text");
        texts.Select(text => (text.Value, text.Text("text-anchor"))).ShouldBe(
        [
            ("Potentially lower returns", "start"), ("Potentially higher returns", "end"), ("Lower risk", "start"), ("Higher risk", "end")
        ]);
        texts.Take(2).ShouldAllBe(text => text.Number("y") < boxes[0].Number("y"));
        texts.Skip(2).ShouldAllBe(text => text.Number("y") > boxes[0].Number("y") + boxes[0].Number("height") && text.Number("y") <= svg.Number("height"));
        svg.Of("path", "risk-arrow").Count.ShouldBe(4);
    }

    [TestCase(0)]
    [TestCase(8)]
    public void ANumberThatIsNoCategory_IsRefused(int category) => Should.Throw<ArgumentOutOfRangeException>(() => Svg(category));
}
