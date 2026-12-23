using MyWealthV2.Domain.AdviceReviews;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AdviceReviews;

/// <summary>Advice-review R16, R17: a portfolio as advice keeps it beside the portfolio of today.</summary>
public class PortfolioComparisonTests
{
    private static readonly Guid Shares = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Bonds = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Cash = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly TestCaseData[] Names =
    [
        new(new[] { "Growth", "Balanced" }, new[] { "balanced", "GROWTH" }, false),
        new(Array.Empty<string>(), Array.Empty<string>(), false),
        new(new[] { "Growth" }, new[] { "Growth", "Aggressive" }, true),
        new(new[] { "Growth", "Aggressive" }, new[] { "Growth" }, true),
        new(new[] { "Growth" }, new[] { "Aggressive" }, true),
        new(Array.Empty<string>(), new[] { "Growth" }, true),
        new(new[] { "Growth" }, Array.Empty<string>(), true)
    ];

    [TestCaseSource(nameof(Names))]
    public void Names_AreComparedAsSets_WithoutRegardToCase_AndSoIsTheirKey(string[] kept, string[] today, bool differ)
    {
        PortfolioComparison.NamesDiffer(kept, today).ShouldBe(differ);
        (PortfolioComparison.KeyOf(kept) != PortfolioComparison.KeyOf(today)).ShouldBe(differ);
    }

    [Test]
    public void Lines_InAnotherOrder_OrWithAWeightWrittenAnotherWay_AreTheSame()
    {
        ComparedLine[] kept = [new(Shares, 80m), new(Bonds, 20m)];
        ComparedLine[] today = [new(Bonds, 20.0000m), new(Shares, 80.00m)];

        PortfolioComparison.LinesDiffer(kept, today).ShouldBeFalse();
        PortfolioComparison.KeyOf(kept).ShouldBe(PortfolioComparison.KeyOf(today));
    }

    [Test]
    public void AnotherWeight_AnotherInstrument_OneMoreAndOneLess_AreAnotherSetOfLines()
    {
        ComparedLine[] kept = [new(Shares, 80m), new(Bonds, 20m)];
        ComparedLine[][] others =
        [
            [new(Shares, 70m), new(Bonds, 30m)],
            [new(Shares, 80m), new(Cash, 20m)],
            [new(Shares, 80m), new(Bonds, 10m), new(Cash, 10m)],
            [new(Shares, 80m)]
        ];

        foreach (var today in others)
        {
            PortfolioComparison.LinesDiffer(kept, today).ShouldBeTrue();
        }

        others.Append(kept).Select(PortfolioComparison.KeyOf).Distinct().Count().ShouldBe(others.Length + 1);
    }

    [Test]
    public void AKey_OfTheLongestLists_FitsAFactKey()
    {
        var names = Enumerable.Range(0, 10).Select(index => new string('n', 100) + index).ToArray();

        PortfolioComparison.KeyOf(names).Length.ShouldBeLessThan(100);
    }
}
