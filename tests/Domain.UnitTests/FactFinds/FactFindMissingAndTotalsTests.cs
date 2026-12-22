using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.FactFinds.FactFindContents;

namespace MyWealthV2.Domain.UnitTests.FactFinds;

/// <summary>Fact-finds R19 to R21: the parts that hold nothing, and the sums of the lines.</summary>
public class FactFindMissingAndTotalsTests
{
    private static readonly FactFindPart[] All = [FactFindPart.FinancialSituation, FactFindPart.Needs, FactFindPart.Goals];

    [Test]
    public void AFactFindWithNothing_AndACustomerWithNone_LackAllThree()
    {
        FactFind.MissingWithoutFactFind.ShouldBe(All);
        Recorded(FactFindContent.Empty).Missing().ShouldBe(All);
    }

    [Test]
    public void EachPartAlone_LeavesTheOtherTwo()
    {
        Recorded(Of(Situation(Line()))).Missing().ShouldBe([FactFindPart.Needs, FactFindPart.Goals]);
        Recorded(Of(needs: Text())).Missing().ShouldBe([FactFindPart.FinancialSituation, FactFindPart.Goals]);
        Recorded(Of(goals: Goals(Goal()))).Missing().ShouldBe([FactFindPart.FinancialSituation, FactFindPart.Needs]);
    }

    [Test]
    public void TheExperience_NeverCounts()
    {
        Recorded(Of(experience: Text())).Missing().ShouldBe(All);
        Recorded(Of(Situation(Line()), Text(), null, Goals(Goal()))).Missing().ShouldBeEmpty();
        Recorded(Of(Situation(Line()))).Missing().ShouldNotBeEmpty();
    }

    [Test]
    public void Totals_AreTheSumsPerCurrencyAndKind_SortedByCode_With0ForAKindWithNoLine()
    {
        var factFind = Recorded(Of(new FactFindSituation(
            Day,
            [
                Line(FactFindLineKind.Income, "Salary", 95000m),
                Line(FactFindLineKind.Income, "Rent", 5000.5m),
                Line(FactFindLineKind.Spending, "Living", 71000m),
                Line(FactFindLineKind.Asset, "Home", 900000m),
                Line(FactFindLineKind.Asset, "Savings", 50000m),
                Line(FactFindLineKind.Debt, "Mortgage", 420000m),
                Line(FactFindLineKind.Asset, "Flat in Sydney", 300000m, "AUD")
            ],
            new FactFindAmount(6000m, "USD"),
            null)));

        factFind.Totals().ShouldBe(
        [
            new FactFindTotal("AUD", 0m, 0m, 300000m, 0m),
            new FactFindTotal("NZD", 100000.5m, 71000m, 950000m, 420000m)
        ]);
    }

    [Test]
    public void WithNoLine_ThereIsNoTotal()
    {
        Recorded(Of(Situation(Line()))).Totals().Count.ShouldBe(1);
        Recorded(Of(new FactFindSituation(Day, [], new FactFindAmount(6000m, "NZD"), null))).Totals().ShouldBeEmpty();
        Recorded(FactFindContent.Empty).Totals().ShouldBeEmpty();
    }

    private static FactFind Recorded(FactFindContent content)
    {
        var factFind = FactFind.Open(7, 42, 5, DateTimeOffset.UnixEpoch);
        factFind.Record(content, 5, DateTimeOffset.UnixEpoch);
        return factFind;
    }
}
