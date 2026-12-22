using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.FactFinds;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.FactFinds.FactFindContents;

namespace MyWealthV2.Domain.UnitTests.FactFinds;

/// <summary>Fact-finds R6, R7, R9, R11, R12, R14 to R17: the least and the most each part of a version holds, with the key and
/// the message of each refusal.</summary>
public class FactFindVersionTests
{
    private const decimal TooLarge = 1_000_000_000_000m;

    [Test]
    public void NothingAtAll_IsStored()
    {
        FactFindContent.Empty.Refusals().ShouldBeEmpty();
    }

    [Test]
    public void EachPartWithoutADay_IsRefused_AtItsKey()
    {
        var content = Of(
            new FactFindSituation(null, [Line()], null, null),
            new FactFindText(null, "Needs"),
            new FactFindText(null, "Experience"),
            new FactFindGoals(null, [Goal()]));

        Refused(content).ShouldBe(
        [
            ("Situation", FactFindContent.StatedOnMessage("Situation")),
            ("Needs", FactFindContent.StatedOnMessage("Needs")),
            ("Experience", FactFindContent.StatedOnMessage("Experience")),
            ("Goals", FactFindContent.StatedOnMessage("Goals"))
        ]);
        FactFindContent.StatedOnMessage("Needs").ShouldBe(
            "Needs.StatedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.");
    }

    [Test]
    public void AStatedDayBefore1900_IsRefused_AndTheFirstDayIsTaken()
    {
        Refused(Of(needs: new FactFindText(new DateOnly(1899, 12, 31), "x")))
            .ShouldBe([("Needs", FactFindContent.StatedOnMessage("Needs"))]);
        Refused(Of(needs: new FactFindText(new DateOnly(1900, 1, 1), "x"))).ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void ASituationWithNothingInIt_IsRefused(string? note)
    {
        Refused(Of(new FactFindSituation(Day, [], null, note)))
            .ShouldBe([("Situation", "Situation must hold a line, SavingsPerYear or a Note.")]);
    }

    [Test]
    public void ASituation_HoldsALine_OrSavings_OrANote()
    {
        Refused(Of(Situation(Line()))).ShouldBeEmpty();
        Refused(Of(new FactFindSituation(Day, [], new FactFindAmount(0m, "NZD"), null))).ShouldBeEmpty();
        Refused(Of(new FactFindSituation(Day, [], null, "Single."))).ShouldBeEmpty();
    }

    [Test]
    public void AnEmptyNote_IsStoredAsNull()
    {
        var factFind = FactFind.Open(7, 42, 5, DateTimeOffset.UnixEpoch);

        factFind.Record(Of(new FactFindSituation(Day, [Line()], null, "  ")), 5, DateTimeOffset.UnixEpoch);

        factFind.WorkingVersion.Lines.Count.ShouldBe(1);
        factFind.WorkingVersion.SituationNote.ShouldBeNull();
    }

    [Test]
    public void ANote_HoldsAtMost2000Characters_AfterTrimming()
    {
        Refused(Of(new FactFindSituation(Day, [], null, $" {new string('n', 2000)} "))).ShouldBeEmpty();
        Refused(Of(new FactFindSituation(Day, [], null, new string('n', 2001))))
            .ShouldBe([("Note", FactFindContent.NoteMessage)]);
    }

    [Test]
    public void ASituation_HoldsAtMost50Lines()
    {
        Refused(Of(Situation(Enumerable.Repeat(Line(), 50).ToArray()))).ShouldBeEmpty();
        Refused(Of(Situation(Enumerable.Repeat(Line(), 51).ToArray())))
            .ShouldBe([("Lines", FactFindContent.LinesLimitMessage)]);
    }

    [Test]
    public void EachKindOfLine_IsTaken_AndNoneOrAnUnknownOneIsRefused()
    {
        foreach (var kind in Enum.GetValues<FactFindLineKind>())
        {
            Refused(Of(Situation(Line(kind)))).ShouldBeEmpty();
        }

        Refused(Of(Situation(Line(null)))).ShouldBe([("Lines", FactFindContent.LineKindMessage)]);
        Refused(Of(Situation(Line((FactFindLineKind)4)))).ShouldBe([("Lines", FactFindContent.LineKindMessage)]);
    }

    [Test]
    public void TheNameOfALine_Holds1To100Characters_AfterTrimming()
    {
        Refused(Of(Situation(Line(name: $" {new string('n', 100)} ")))).ShouldBeEmpty();
        foreach (var name in new[] { null, "", "  ", new string('n', 101) })
        {
            Refused(Of(Situation(Line(name: name)))).ShouldBe([("Lines", FactFindContent.LineNameMessage)]);
        }
    }

    [Test]
    public void TheAmountOfALine_IsMoreThan0_WithAtMost4Places()
    {
        foreach (var amount in new[] { 0.0001m, 1m, TooLarge - 0.0001m })
        {
            Refused(Of(Situation(Line(amount: amount)))).ShouldBeEmpty();
        }

        foreach (var amount in new decimal?[] { null, 0m, -1m, 1.00001m, TooLarge })
        {
            Refused(Of(Situation(Line(amount: amount)))).ShouldBe([("Lines", FactFindContent.LineAmountMessage)]);
        }
    }

    [TestCase(null)]
    [TestCase(" ")]
    public void ALineWithoutACurrency_IsRefused(string? currency)
    {
        Refused(Of(Situation(Line(currency: currency)))).ShouldBe([("Lines", FactFindContent.LineCurrencyMessage)]);
    }

    [Test]
    public void TheSameFaultOnTwoLines_IsSaidOnce()
    {
        Refused(Of(Situation(Line(name: null), Line(name: null), Line(amount: 0m)))).ShouldBe(
            [("Lines", FactFindContent.LineNameMessage), ("Lines", FactFindContent.LineAmountMessage)]);
    }

    [Test]
    public void SavingsPerYear_Is0OrMore_WithAnAmountAndACurrency()
    {
        foreach (var amount in new[] { 0m, 6000.1234m })
        {
            Refused(Savings(amount, "NZD")).ShouldBeEmpty();
        }

        foreach (var amount in new decimal?[] { null, -0.01m, 1.00001m, TooLarge })
        {
            Refused(Savings(amount, "NZD")).ShouldBe([("SavingsPerYear", FactFindContent.SavingsAmountMessage)]);
        }

        Refused(Savings(1m, null)).ShouldBe([("SavingsPerYear", FactFindContent.SavingsCurrencyMessage)]);
    }

    [Test]
    public void NeedsAndExperience_Hold1To2000Characters_AfterTrimming()
    {
        var longest = $" {new string('t', 2000)} ";
        Refused(Of(needs: Text(longest), experience: Text(longest))).ShouldBeEmpty();
        foreach (var text in new[] { null, "", "  ", new string('t', 2001) })
        {
            Refused(Of(needs: Text(text), experience: Text(text))).ShouldBe(
            [
                ("Needs", FactFindContent.NeedsTextMessage),
                ("Experience", FactFindContent.ExperienceTextMessage)
            ]);
        }
    }

    [Test]
    public void TheGoals_Are1To20()
    {
        Refused(Of(goals: Goals(Enumerable.Repeat(Goal(), 20).ToArray()))).ShouldBeEmpty();
        Refused(Of(goals: Goals())).ShouldBe([("Goals", FactFindContent.GoalsCountMessage)]);
        Refused(Of(goals: Goals(Enumerable.Repeat(Goal(), 21).ToArray())))
            .ShouldBe([("Goals", FactFindContent.GoalsCountMessage)]);
    }

    [Test]
    public void TheNameOfAGoal_Holds1To100Characters_AfterTrimming()
    {
        Refused(Of(goals: Goals(Goal($" {new string('g', 100)} ")))).ShouldBeEmpty();
        foreach (var name in new[] { null, "", "  ", new string('g', 101) })
        {
            Refused(Of(goals: Goals(Goal(name)))).ShouldBe([("Goals", FactFindContent.GoalNameMessage)]);
        }
    }

    [Test]
    public void EachImportance_IsTaken_AndNoneOrAnUnknownOneIsRefused()
    {
        foreach (var importance in Enum.GetValues<GoalImportance>())
        {
            Refused(Of(goals: Goals(Goal(importance: importance)))).ShouldBeEmpty();
        }

        Refused(Of(goals: Goals(Goal(importance: null)))).ShouldBe([("Goals", FactFindContent.GoalImportanceMessage)]);
        Refused(Of(goals: Goals(Goal(importance: (GoalImportance)3))))
            .ShouldBe([("Goals", FactFindContent.GoalImportanceMessage)]);
    }

    [Test]
    public void TheAmountOfAGoal_IsNone_OrMoreThan0_WithACurrency()
    {
        Refused(Of(goals: Goals(Goal(amount: new FactFindAmount(0.0001m, "NZD"))))).ShouldBeEmpty();
        foreach (var amount in new decimal?[] { null, 0m, -1m, 1.00001m, TooLarge })
        {
            Refused(Of(goals: Goals(Goal(amount: new FactFindAmount(amount, "NZD")))))
                .ShouldBe([("Goals", FactFindContent.GoalAmountMessage)]);
        }

        Refused(Of(goals: Goals(Goal(amount: new FactFindAmount(1m, null)))))
            .ShouldBe([("Goals", FactFindContent.GoalCurrencyMessage)]);
    }

    [Test]
    public void TheTargetDate_IsNone_OrFrom1900To2200()
    {
        foreach (var day in new[] { new DateOnly(1900, 1, 1), new DateOnly(2020, 1, 1), new DateOnly(2200, 12, 31) })
        {
            Refused(Of(goals: Goals(Goal(targetDate: day)))).ShouldBeEmpty();
        }

        foreach (var day in new[] { new DateOnly(1899, 12, 31), new DateOnly(2201, 1, 1) })
        {
            Refused(Of(goals: Goals(Goal(targetDate: day)))).ShouldBe([("Goals", FactFindContent.GoalTargetDateMessage)]);
        }
    }

    [Test]
    public void TheSameIdOnTwoGoals_IsRefused()
    {
        var id = Guid.NewGuid();
        Refused(Of(goals: Goals(Goal("A", id), Goal("B", id)))).ShouldBe([("Goals", FactFindContent.GoalIdMessage)]);
        Refused(Of(goals: Goals(Goal("A"), Goal("B")))).ShouldBeEmpty();
    }

    [Test]
    public void Record_ThrowsTheFirstRefusal_AndNothingChanges()
    {
        var factFind = FactFind.Open(7, 42, 5, DateTimeOffset.UnixEpoch);

        Should.Throw<DomainException>(() => factFind.Record(
                Of(Situation(Line()), new FactFindText(null, "Needs")), 6, DateTimeOffset.UnixEpoch.AddDays(1)))
            .Message.ShouldBe(FactFindContent.StatedOnMessage("Needs"));

        factFind.WorkingVersion.Lines.ShouldBeEmpty();
        factFind.WorkingVersion.UpdatedByUserId.ShouldBe(5);
    }

    private static FactFindContent Savings(decimal? amount, string? currency) =>
        Of(new FactFindSituation(Day, [], new FactFindAmount(amount, currency), null));

    private static (string, string)[] Refused(FactFindContent content) =>
        content.Refusals().Select(refusal => (refusal.Field, refusal.Message)).ToArray();
}
