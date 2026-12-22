using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.FactFinds;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.FactFinds.FactFindContents;

namespace MyWealthV2.Domain.UnitTests.FactFinds;

/// <summary>Fact-finds R4 to R6, R17, R25: the fact find, its version and the ids of its goals.</summary>
public class FactFindTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 23, 1, 15, 0, TimeSpan.Zero);

    [Test]
    public void Open_MakesVersion1_WithFourEmptyParts()
    {
        var factFind = FactFind.Open(7, 42, 5, At);

        factFind.TenantId.ShouldBe(7);
        factFind.CustomerId.ShouldBe(42);
        factFind.Goals.ShouldBeEmpty();
        var version = factFind.Versions.ShouldHaveSingleItem();
        version.ShouldBeSameAs(factFind.WorkingVersion);
        version.TenantId.ShouldBe(7);
        version.Number.ShouldBe(1);
        version.UpdatedByUserId.ShouldBe(5);
        version.UpdatedAt.ShouldBe(At);
        ShouldBeEmpty(version);
        factFind.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Record_StoresTheFourParts_AndWhoWroteThem()
    {
        var factFind = FactFind.Open(7, 42, 5, At);

        factFind.Record(
            Of(
                new FactFindSituation(
                    Day,
                    [Line(), Line(FactFindLineKind.Debt, " Mortgage ", 420000.1234m, "nzd")],
                    new FactFindAmount(6000m, "NZD"),
                    " Single. "),
                Text(" Long term. "),
                new FactFindText(Day.AddDays(1), "A growth fund."),
                new FactFindGoals(
                    Day.AddDays(2),
                    [Goal(" Retire at 65 ", amount: new FactFindAmount(40000m, "NZD"), targetDate: new DateOnly(2051, 6, 30))])),
            6,
            At.AddDays(5));

        var version = factFind.Versions.ShouldHaveSingleItem();
        version.Number.ShouldBe(1);
        version.UpdatedByUserId.ShouldBe(6);
        version.UpdatedAt.ShouldBe(At.AddDays(5));
        version.SituationStatedOn.ShouldBe(Day);
        version.LinesInOrder().Select(line => (line.Kind, line.Name, line.Amount)).ShouldBe(
        [
            (FactFindLineKind.Income, "Salary", Money.Create(95000m, "NZD")),
            (FactFindLineKind.Debt, "Mortgage", Money.Create(420000.1234m, "NZD"))
        ]);
        version.Lines.ShouldAllBe(line => line.TenantId == 7);
        version.SavingsPerYear.ShouldBe(Money.Create(6000m, "NZD"));
        version.SituationNote.ShouldBe("Single.");
        version.NeedsStatedOn.ShouldBe(Day);
        version.Needs.ShouldBe("Long term.");
        version.ExperienceStatedOn.ShouldBe(Day.AddDays(1));
        version.Experience.ShouldBe("A growth fund.");
        version.GoalsStatedOn.ShouldBe(Day.AddDays(2));
        var goal = version.Goals.ShouldHaveSingleItem();
        goal.TenantId.ShouldBe(7);
        goal.Goal.ShouldBeSameAs(factFind.Goals.ShouldHaveSingleItem());
        goal.Goal.TenantId.ShouldBe(7);
        goal.Goal.PublicId.ShouldNotBe(Guid.Empty);
        goal.Name.ShouldBe("Retire at 65");
        goal.Amount.ShouldBe(Money.Create(40000m, "NZD"));
        goal.TargetDate.ShouldBe(new DateOnly(2051, 6, 30));
        goal.Importance.ShouldBe(GoalImportance.Essential);
        factFind.DomainEvents.ShouldBeEmpty();
    }

    [Test]
    public void Record_ReplacesEverything_AndKeepsTheNumber()
    {
        var factFind = Recorded(Of(
            new FactFindSituation(Day, [Line(), Line(name: "Rent")], new FactFindAmount(1m, "NZD"), "Note"),
            Text(),
            Text(),
            Goals(Goal())));

        factFind.Record(Of(Situation(Line(name: "Pension", currency: "AUD"))), 5, At);

        factFind.WorkingVersion.Number.ShouldBe(1);
        factFind.WorkingVersion.LinesInOrder().ShouldHaveSingleItem().Name.ShouldBe("Pension");
        factFind.WorkingVersion.SavingsPerYear.ShouldBeNull();
        factFind.WorkingVersion.SituationNote.ShouldBeNull();
        factFind.WorkingVersion.NeedsStatedOn.ShouldBeNull();
        factFind.WorkingVersion.Needs.ShouldBeNull();

        factFind.Record(FactFindContent.Empty, 5, At);

        factFind.Versions.Count.ShouldBe(1);
        ShouldBeEmpty(factFind.WorkingVersion);
        factFind.Goals.ShouldBeEmpty();
    }

    [Test]
    public void AGoalSentWithItsId_StaysTheSameGoal_OneWithoutIsNew_AndOneLeftOutIsGone()
    {
        var factFind = Recorded(Of(goals: Goals(Goal("Retire"), Goal("Boat"), Goal("House"))));
        var before = factFind.WorkingVersion.GoalsInOrder().Select(goal => goal.Goal).ToList();

        factFind.Record(
            Of(goals: Goals(
                Goal("Big house", before[2].PublicId, importance: GoalImportance.NiceToHave),
                Goal("Travel"),
                Goal("Retire early", before[0].PublicId))),
            5,
            At);

        var after = factFind.WorkingVersion.GoalsInOrder();
        after.Select(goal => goal.Name).ShouldBe(["Big house", "Travel", "Retire early"]);
        after[0].Goal.ShouldBeSameAs(before[2]);
        after[0].Importance.ShouldBe(GoalImportance.NiceToHave);
        after[1].Goal.PublicId.ShouldNotBeOneOf(before.Select(goal => goal.PublicId).ToArray());
        after[2].Goal.ShouldBeSameAs(before[0]);
        factFind.Goals.Count.ShouldBe(3);
        factFind.Goals.ShouldNotContain(before[1]);
    }

    [Test]
    public void AReorder_GivesNoGoalAPositionThatAStoredRowHad()
    {
        var factFind = Recorded(Of(goals: Goals(Goal("A"), Goal("B"))));
        for (var write = 0; write < 4; write++)
        {
            var stored = factFind.WorkingVersion.GoalsInOrder();
            var positions = stored.Select(goal => goal.Position).ToArray();

            factFind.Record(
                Of(goals: Goals(stored.Reverse().Select(goal => Goal(goal.Name, goal.Goal.PublicId)).ToArray())), 5, At);

            factFind.WorkingVersion.Goals.ShouldAllBe(goal => !positions.Contains(goal.Position) && goal.Position >= 0);
            factFind.WorkingVersion.Goals.Max(goal => goal.Position).ShouldBeLessThan(2 * FactFindContent.MaxGoals);
        }
    }

    [Test]
    public void AnIdThatIsNotAGoalOfThisFactFind_IsRefused_AndNothingChanges()
    {
        var factFind = Recorded(Of(goals: Goals(Goal("Retire"))));
        var foreign = Of(goals: Goals(Goal("Boat", Guid.NewGuid())));

        factFind.GoalIdRefusal(foreign).ShouldBe(new FactFindRefusal("Goals", FactFindContent.GoalIdMessage));
        Should.Throw<DomainException>(() => factFind.Record(foreign, 5, At)).Message.ShouldBe(FactFindContent.GoalIdMessage);
        factFind.WorkingVersion.Goals.ShouldHaveSingleItem().Name.ShouldBe("Retire");
        factFind.GoalIdRefusal(FactFindContent.Empty).ShouldBeNull();
    }

    [Test]
    public void TheSameIdTwice_IsRefused()
    {
        var factFind = Recorded(Of(goals: Goals(Goal("Retire"))));
        var id = factFind.Goals[0].PublicId;

        Should.Throw<DomainException>(() => factFind.Record(Of(goals: Goals(Goal("A", id), Goal("B", id))), 5, At))
            .Message.ShouldBe(FactFindContent.GoalIdMessage);
    }

    private static FactFind Recorded(FactFindContent content)
    {
        var factFind = FactFind.Open(7, 42, 5, At);
        factFind.Record(content, 5, At);
        factFind.WorkingVersion.Goals.Count.ShouldBe(content.Goals?.Items.Count ?? 0);
        return factFind;
    }

    private static void ShouldBeEmpty(FactFindVersion version)
    {
        version.SituationStatedOn.ShouldBeNull();
        version.Lines.ShouldBeEmpty();
        version.SavingsPerYear.ShouldBeNull();
        version.SituationNote.ShouldBeNull();
        version.NeedsStatedOn.ShouldBeNull();
        version.Needs.ShouldBeNull();
        version.ExperienceStatedOn.ShouldBeNull();
        version.Experience.ShouldBeNull();
        version.GoalsStatedOn.ShouldBeNull();
        version.Goals.ShouldBeEmpty();
    }
}
