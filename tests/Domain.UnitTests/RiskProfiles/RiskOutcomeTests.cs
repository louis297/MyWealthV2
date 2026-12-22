using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.RiskProfiles;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.RiskProfiles.RiskQuestionnaires;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Risk-profiles R15 to R18 and R21: the score, its profile, the ceiling and the worked-out profile, and which sets of
/// answers are taken.</summary>
public class RiskOutcomeTests
{
    private const string AnswersMessage = "Answers must give one answer of the version to each of its questions.";

    [Test]
    public void TheAnswersOfRiley_Give19_AndGrowth_WithNoCeiling()
    {
        Of(RiskQuestionnaireVersion.Starting(7), Riley).ShouldBe((19, "Growth", null, "", "Growth"));
    }

    [Test]
    public void TheAnswersOfKiri_Give21_AndGrowth_LoweredToTheCeilingOfQuestion8()
    {
        Of(RiskQuestionnaireVersion.Starting(7), Kiri).ShouldBe((21, "Growth", "Conservative", "8", "Conservative"));
    }

    [TestCase(1, 0, "Defensive")]
    [TestCase(2, 2, "Defensive")]
    [TestCase(3, 3, "Balanced")]
    [TestCase(4, 5, "Balanced")]
    [TestCase(5, 6, "Growth")]
    [TestCase(6, 100, "Growth")]
    public void TheProfileOfAScore_IsTheHighestWhoseScoreFromIsNotAboveIt(int answer, int score, string profile)
    {
        // Aggressive has no ScoreFrom: no sum gives it.
        var version = Version(Tolerance(0, 2, 3, 5, 6, 100));

        Of(version, answer).ShouldBe((score, profile, null, "", profile));
    }

    [Test]
    public void AProfileWithNoScoreFrom_BelowTheOthers_IsGivenByNoSum()
    {
        var version = RiskQuestionnaireVersion.Write(7, 2, RiskQuestionnaires.Of(
            profiles: [Profile("None", null), Profile("Low", 0), Profile("High", 4)], questions: [Tolerance(0, 4)]));

        Of(version, 1).ShouldBe((0, "Low", null, "", "Low"));
        Of(version, 2).ShouldBe((4, "High", null, "", "High"));
    }

    [Test]
    public void TheScore_AddsTheToleranceAnswersOnly()
    {
        Of(Version(Tolerance(1, 2), Capacity(null, null), Tolerance(1, 2)), 2, 1, 1).ShouldBe((3, "Balanced", null, "", "Balanced"));
    }

    [Test]
    public void ACeilingAtOrAboveTheProfileOfTheScore_IsThere_AndChangesNothing()
    {
        var version = Version(Tolerance(0, 3), Capacity("Growth", "Balanced"));

        Of(version, 2, 1).ShouldBe((3, "Balanced", "Growth", "2", "Balanced"));
        Of(version, 2, 2).ShouldBe((3, "Balanced", "Balanced", "2", "Balanced"));
    }

    [Test]
    public void TheLowestCeilingCounts_AndEveryQuestionThatSetsIt_IsNamedInRisingOrder()
    {
        var version = Version(
            Capacity("Defensive", null), Tolerance(0, 6), Capacity("Balanced", null), Capacity("Growth", "Defensive"));

        // The answers are sent in another order than the questions.
        var outcome = version.Outcome([new(4, 2), new(3, 1), new(2, 2), new(1, 1)]);

        Read(outcome).ShouldBe((6, "Growth", "Defensive", "1,4", "Defensive"));
    }

    [Test]
    public void AnswersThatAreNotOneToEachQuestion_AreRefused()
    {
        var version = Version(Tolerance(0, 3), Capacity());

        version.AnswersRefusal([new(1, 1), new(2, 2)]).ShouldBeNull();
        foreach (var answers in new RiskAnswerChoice[][]
                 {
                     [],
                     [new(1, 1)],
                     [new(1, 1), new(1, 2)],
                     [new(1, 1), new(2, 1), new(2, 2)],
                     [new(1, 1), new(2, 1), new(3, 1)],
                     [new(1, 1), new(3, 1)],
                     [new(1, 1), new(2, 3)],
                     [new(1, 0), new(2, 1)]
                 })
        {
            version.AnswersRefusal(answers).ShouldBe(new RiskProfileRefusal("Answers", AnswersMessage));
            Should.Throw<DomainException>(() => version.Outcome(answers));
        }
    }

    private static RiskQuestionnaireVersion Version(params RiskQuestionEntry[] questions) =>
        RiskQuestionnaireVersion.Write(7, 2, RiskQuestionnaires.Of(questions: questions));

    private static (int, string, string?, string, string) Of(RiskQuestionnaireVersion version, params int[] answers) =>
        Read(version.Outcome(Choices(answers)));

    private static (int, string, string?, string, string) Read(RiskOutcome outcome) =>
        (outcome.Score, outcome.ScoreProfile.Name, outcome.Ceiling?.Name, string.Join(",", outcome.CeilingFrom),
            outcome.WorkedOutProfile.Name);
}
