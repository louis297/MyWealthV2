using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.RiskProfiles;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.RiskProfiles.RiskQuestionnaires;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Risk-profiles R7 to R10 and §4.3: the least and the most each part of a questionnaire holds, with the key and the
/// message of each refusal, and the starting questionnaire.</summary>
public class RiskQuestionnaireContentTests
{
    private const string NameMessage = "Name is required and must be at most 100 characters.";

    private const string ProfilesMessage =
        "Profiles must list 2 to 10 risk profiles from the least risk to the most, each with a name of 1 to 50 characters used once. ScoreFrom is 0 on the first profile that has one and rises along the list.";

    private const string QuestionsMessage =
        "Questions must list 1 to 40 questions, at least one of the kind Tolerance, each with a text of 1 to 300 characters and 2 to 6 answers. An answer of a Tolerance question has a score from 0 to 100 and no ceiling. An answer of a Capacity question has no score, and a ceiling that is null or a profile of this document.";

    [Test]
    public void ADocumentOfEveryPart_IsStored_WithItsTextsTrimmed()
    {
        var content = Of(
            "  Risk questionnaire 2027 ",
            [Profile(" Defensive ", 0, "  Steady. "), Profile("Growth", 3, "  "), Profile("Aggressive", null)],
            [new RiskQuestionEntry(RiskQuestionKind.Tolerance, " What? ", [Answer(" A ", 0), Answer("B", 100)]), Capacity(" gROWTH ", null)]);

        content.Refusals().ShouldBeEmpty();
        var version = RiskQuestionnaireVersion.Write(7, 2, content);

        (version.TenantId, version.Number, version.Name, version.IsStarting).ShouldBe((7, 2, "Risk questionnaire 2027", false));
        version.ProfilesInOrder().Select(row => (row.TenantId, row.Position, row.Name, row.Description, row.ScoreFrom)).ShouldBe(
            [(7, 0, "Defensive", "Steady.", (int?)0), (7, 1, "Growth", null, 3), (7, 2, "Aggressive", null, null)]);
        var questions = version.QuestionsInOrder();
        questions.Select(row => (row.TenantId, row.Number, row.Kind)).ShouldBe(
            [(7, 1, RiskQuestionKind.Tolerance), (7, 2, RiskQuestionKind.Capacity)]);
        questions[0].Text.ShouldBe("What?");
        questions[0].AnswersInOrder().Select(row => (row.TenantId, row.Number, row.Text, row.Score, row.Ceiling)).ShouldBe(
            [(7, 1, "A", (int?)0, null), (7, 2, "B", 100, null)]);
        questions[1].AnswersInOrder().Select(row => (row.Score, row.Ceiling?.Name)).ShouldBe([(null, "Growth"), (null, null)]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ANameThatIsMissing_IsRefused(string? name)
    {
        Refused(Of(name)).ShouldBe([("Name", NameMessage)]);
    }

    [Test]
    public void AName_IsAtMost100Characters()
    {
        Refused(Of(new string('x', 100))).ShouldBeEmpty();
        Refused(Of(new string('x', 101))).ShouldBe([("Name", NameMessage)]);
    }

    [TestCase(1, false)]
    [TestCase(2, true)]
    [TestCase(10, true)]
    [TestCase(11, false)]
    public void AVersion_Has2To10Profiles(int count, bool stored)
    {
        ProfilesCase(stored, Enumerable.Range(0, count).Select(index => Profile($"Profile {index}", index * 2)).ToArray());
    }

    [Test]
    public void TheNameOfAProfile_Is1To50Characters_UsedOnceWithoutRegardToCase()
    {
        ProfilesCase(true, Profile(new string('x', 50), 0), Profile("b", 1));
        ProfilesCase(false, Profile(new string('x', 51), 0), Profile("b", 1));
        ProfilesCase(false, Profile(null, 0), Profile("b", 1));
        ProfilesCase(false, Profile("  ", 0), Profile("b", 1));
        ProfilesCase(false, Profile("Growth", 0), Profile(" gROWTH ", 1));
    }

    [Test]
    public void TheDescriptionOfAProfile_IsAtMost500Characters()
    {
        ProfilesCase(true, Profile("a", 0, new string('x', 500)), Profile("b", 1, ""));
        ProfilesCase(false, Profile("a", 0, new string('x', 501)), Profile("b", 1));
    }

    [Test]
    public void ScoreFrom_Is0OnTheFirstThatHasOne_AndRisesAlongTheList()
    {
        ProfilesCase(true, Profile("a", null), Profile("b", 0), Profile("c", null), Profile("d", 4000));
        ProfilesCase(true, Profile("a", null), Profile("b", 0));
        ProfilesCase(false, Profile("a", null), Profile("b", null));
        ProfilesCase(false, Profile("a", 1), Profile("b", 2));
        ProfilesCase(false, Profile("a", null), Profile("b", 1));
        ProfilesCase(false, Profile("a", 0), Profile("b", 0));
        ProfilesCase(false, Profile("a", 0), Profile("b", 5), Profile("c", 4));
        ProfilesCase(false, Profile("a", 0), Profile("b", 5), Profile("c", null), Profile("d", 5));
        ProfilesCase(false, Profile("a", -1), Profile("b", 0));
        ProfilesCase(false, Profile("a", 0), Profile("b", 4001));
    }

    [TestCase(0, false)]
    [TestCase(1, true)]
    [TestCase(40, true)]
    [TestCase(41, false)]
    public void AVersion_Has1To40Questions(int count, bool stored)
    {
        QuestionsCase(stored, Enumerable.Range(0, count).Select(_ => Tolerance()).ToArray());
    }

    [Test]
    public void AtLeastOneQuestion_IsAToleranceQuestion_AndEachHasAKind()
    {
        QuestionsCase(false, Capacity());
        QuestionsCase(false, Tolerance(), new RiskQuestionEntry(null, "What?", [Answer(), Answer()]));
        QuestionsCase(false, Tolerance(), new RiskQuestionEntry((RiskQuestionKind)2, "What?", [Answer(), Answer()]));
    }

    [TestCase(300, true)]
    [TestCase(301, false)]
    [TestCase(0, false)]
    public void TheTextOfAQuestion_Is1To300Characters(int length, bool stored)
    {
        QuestionsCase(stored, new RiskQuestionEntry(RiskQuestionKind.Tolerance, new string('x', length), [Answer(score: 0), Answer(score: 1)]));
    }

    [TestCase(1, false)]
    [TestCase(2, true)]
    [TestCase(6, true)]
    [TestCase(7, false)]
    public void AQuestion_Has2To6Answers(int count, bool stored)
    {
        QuestionsCase(stored, Tolerance(Enumerable.Range(0, count).ToArray()));
        QuestionsCase(stored, Tolerance(), Capacity(new string?[count]));
    }

    [TestCase(200, true)]
    [TestCase(201, false)]
    [TestCase(0, false)]
    public void TheTextOfAnAnswer_Is1To200Characters(int length, bool stored)
    {
        QuestionsCase(stored, new RiskQuestionEntry(
            RiskQuestionKind.Tolerance, "What?", [Answer(new string('x', length), 0), Answer(score: 1)]));
    }

    [Test]
    public void AToleranceAnswer_HasAScoreFrom0To100_AndNoCeiling()
    {
        QuestionsCase(true, Tolerance(0, 100));
        QuestionsCase(true, Tolerance(3, 3));
        QuestionsCase(false, Tolerance(-1, 100));
        QuestionsCase(false, Tolerance(0, 101));
        QuestionsCase(false, new RiskQuestionEntry(RiskQuestionKind.Tolerance, "What?", [Answer(score: 0), Answer()]));
        QuestionsCase(false, new RiskQuestionEntry(
            RiskQuestionKind.Tolerance, "What?", [Answer(score: 0), Answer(score: 1, ceiling: "Growth")]));
    }

    [Test]
    public void ACapacityAnswer_HasNoScore_AndACeilingThatIsNullOrAProfileOfTheDocument()
    {
        QuestionsCase(true, Tolerance(), Capacity(null, null));
        QuestionsCase(true, Tolerance(), Capacity(" dEFENSIVE ", "Aggressive"));
        QuestionsCase(false, Tolerance(), Capacity("Conservative", null));
        QuestionsCase(false, Tolerance(), Capacity("", null));
        QuestionsCase(false, Tolerance(), new RiskQuestionEntry(RiskQuestionKind.Capacity, "What?", [Answer(score: 0), Answer()]));
    }

    [Test]
    public void EachPartIsReportedOnce_AtItsKey_AndAWriteOfItThrows()
    {
        var content = Of("", [Profile("", 1)], [Capacity("x", "y")]);

        Refused(content).ShouldBe([("Name", NameMessage), ("Profiles", ProfilesMessage), ("Questions", QuestionsMessage)]);
        Should.Throw<DomainException>(() => RiskQuestionnaireVersion.Write(7, 2, content));
    }

    [Test]
    public void AWrittenVersion_HasANumberAbove1()
    {
        Should.Throw<DomainException>(() => RiskQuestionnaireVersion.Write(7, 1, Of()));
    }

    [Test]
    public void TheStartingQuestionnaire_IsVersion1_WithFiveProfiles_SevenToleranceAndThreeCapacityQuestions()
    {
        RiskQuestionnaireContent.Starting.Refusals().ShouldBeEmpty();
        var version = RiskQuestionnaireVersion.Starting(7);

        (version.TenantId, version.Number, version.Name, version.IsStarting).ShouldBe((7, 1, "Starting example", true));
        version.ProfilesInOrder().Select(row => (row.Name, row.ScoreFrom)).ShouldBe(
            [("Defensive", (int?)0), ("Conservative", 6), ("Balanced", 12), ("Growth", 18), ("Aggressive", 24)]);
        version.Profiles.ShouldAllBe(row => row.Description != null);
        (version.LowestScore(), version.HighestScore()).ShouldBe((0, 28));

        var questions = version.QuestionsInOrder();
        questions.Take(7).Select(row => string.Join(",", row.AnswersInOrder().Select(answer => answer.Score))).ShouldBe(
            ["0,1,2,3,4", "0,1,2,3,4", "0,1,2,3,4", "0,1,3,4", "0,1,3,4", "0,1,3,4", "0,2,4"]);
        questions.Skip(7).Select(row => string.Join(",", row.AnswersInOrder().Select(answer => answer.Ceiling?.Name ?? "none"))).ShouldBe(
            ["Defensive,Conservative,Balanced,none", "Conservative,Balanced,none", "Defensive,Balanced,none"]);
        questions[7].Text.ShouldBe("When do you expect to start spending most of this money?");
        questions[7].AnswersInOrder()[1].Text.ShouldBe("In 3 to 5 years");
    }

    [Test]
    public void TheLowestAndTheHighestScore_AreOfTheToleranceQuestionsOnly()
    {
        var version = RiskQuestionnaireVersion.Write(7, 2, Of(questions: [Tolerance(5, 2), Tolerance(1, 9, 4), Capacity()]));

        (version.LowestScore(), version.HighestScore()).ShouldBe((3, 14));
    }

    private static void ProfilesCase(bool stored, params RiskProfileEntry[] profiles) =>
        Refused(Of(profiles: profiles, questions: [Tolerance()])).ShouldBe(stored ? [] : [("Profiles", ProfilesMessage)]);

    private static void QuestionsCase(bool stored, params RiskQuestionEntry[] questions) =>
        Refused(Of(questions: questions)).ShouldBe(stored ? [] : [("Questions", QuestionsMessage)]);

    private static List<(string, string)> Refused(RiskQuestionnaireContent content) =>
        content.Refusals().Select(refusal => (refusal.Field, refusal.Message)).ToList();
}
