using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.FactFinds.FactFindContents;

namespace MyWealthV2.Domain.UnitTests.FactFinds;

/// <summary>Advice-records R28: a version that given advice rests on is kept, and the next write starts a new one.</summary>
public class FactFindVersionKeepTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 1, 15, 0, TimeSpan.Zero);

    [Test]
    public void Keep_MarksTheWorkingVersion_AndLeavesItsNumber()
    {
        var factFind = Recorded();
        factFind.WorkingVersion.KeptAt.ShouldBeNull();

        var kept = factFind.Keep(At.AddDays(6));

        kept.ShouldBeSameAs(factFind.WorkingVersion);
        kept.Number.ShouldBe(1);
        kept.KeptAt.ShouldBe(At.AddDays(6));
        factFind.Versions.Count.ShouldBe(1);
    }

    [Test]
    public void ASecondKeep_KeepsTheFirstTime()
    {
        var factFind = Recorded();
        factFind.Keep(At.AddDays(6));

        factFind.Keep(At.AddDays(7)).KeptAt.ShouldBe(At.AddDays(6));
        factFind.Versions.Count.ShouldBe(1);
    }

    [Test]
    public void ARecordWithoutAKeep_StillReplacesVersion1()
    {
        var factFind = Recorded();

        factFind.Record(Of(needs: Text("Another need.")), 6, At.AddDays(1));

        factFind.Versions.ShouldHaveSingleItem().Number.ShouldBe(1);
        factFind.WorkingVersion.Needs.ShouldBe("Another need.");
    }

    [Test]
    public void ARecordAfterAKeep_StartsVersion2_AndLeavesVersion1AsItWas()
    {
        var factFind = Recorded();
        var first = factFind.Keep(At.AddDays(6));
        var goal = first.GoalsInOrder()[0].Goal;

        factFind.Record(
            Of(
                Situation(Line(), Line(FactFindLineKind.Debt, "Car loan", 9000m)),
                Text("Another need."),
                goals: Goals(Goal("Retire at 60", goal.PublicId), Goal("A boat"))),
            6,
            At.AddDays(8));

        factFind.Versions.Count.ShouldBe(2);
        var second = factFind.WorkingVersion;
        (second.Number, second.KeptAt, second.TenantId).ShouldBe((2, null, 7));
        (second.UpdatedByUserId, second.UpdatedAt).ShouldBe((6, At.AddDays(8)));
        second.LinesInOrder().Select(line => line.Name).ShouldBe(["Salary", "Car loan"]);
        second.GoalsInOrder().Select(row => row.Name).ShouldBe(["Retire at 60", "A boat"]);
        second.GoalsInOrder()[0].Goal.ShouldBeSameAs(goal, "a goal keeps its id in both versions");

        (first.Number, first.KeptAt).ShouldBe((1, At.AddDays(6)));
        (first.UpdatedByUserId, first.UpdatedAt).ShouldBe((5, At));
        first.LinesInOrder().Select(line => line.Name).ShouldBe(["Salary"]);
        first.Needs.ShouldBe("Long term.");
        first.GoalsInOrder().Select(row => row.Name).ShouldBe(["Retire at 65", "Help a niece"]);
    }

    [Test]
    public void AGoalThatOnlyAKeptVersionNames_StaysAGoalOfTheFactFind()
    {
        var factFind = Recorded();
        var niece = factFind.Keep(At).GoalsInOrder()[1].Goal;

        factFind.Record(Of(goals: Goals(Goal("A boat"))), 6, At.AddDays(1));
        factFind.Goals.Count.ShouldBe(3);
        var boat = factFind.WorkingVersion.GoalsInOrder()[0].Goal;

        factFind.Record(Of(goals: Goals(Goal("Help a niece", niece.PublicId))), 6, At.AddDays(2));

        factFind.Versions.Count.ShouldBe(2, "only the kept version starts a new one");
        factFind.WorkingVersion.GoalsInOrder().ShouldHaveSingleItem().Goal.ShouldBeSameAs(niece);
        factFind.Goals.ShouldNotContain(boat, "no version names it any more");
        factFind.Goals.Count.ShouldBe(2);
    }

    [Test]
    public void MissingAndTotals_AreThoseOfEachVersion()
    {
        var factFind = Recorded();
        var first = factFind.Keep(At);

        factFind.Record(Of(Situation(Line(amount: 100000m, currency: "AUD"))), 6, At.AddDays(1));

        first.Missing().ShouldBeEmpty();
        first.Totals().ShouldBe([new FactFindTotal("NZD", 95000m, 0m, 0m, 0m)]);
        factFind.Missing().ShouldBe([FactFindPart.Needs, FactFindPart.Goals]);
        factFind.WorkingVersion.Missing().ShouldBe(factFind.Missing());
        factFind.Totals().ShouldBe([new FactFindTotal("AUD", 100000m, 0m, 0m, 0m)]);
    }

    private static FactFind Recorded()
    {
        var factFind = FactFind.Open(7, 42, 5, At);
        factFind.Record(Of(Situation(Line()), Text(), null, Goals(Goal(), Goal("Help a niece"))), 5, At);
        return factFind;
    }
}
