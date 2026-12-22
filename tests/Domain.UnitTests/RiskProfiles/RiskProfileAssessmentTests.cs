using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.RiskProfiles;
using NUnit.Framework;
using Shouldly;
using static MyWealthV2.Domain.UnitTests.RiskProfiles.RiskQuestionnaires;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Risk-profiles R21, R23 to R26 and R28: what an assessment takes and keeps, its withdrawal and its marks.</summary>
public class RiskProfileAssessmentTests
{
    private const string Reason = "We agreed that the first five years are held apart.";

    private const string ReasonMessage =
        "Reason is required when Profile is not the profile the answers give, and is not taken otherwise.";

    private static readonly DateOnly Day = new(2026, 12, 23);

    private static readonly DateTimeOffset At = new(2026, 12, 23, 3, 40, 0, TimeSpan.Zero);

    [Test]
    public void WithNoProfileNamed_TheWorkedOutProfileIsSet_AndEverythingIsKept()
    {
        var version = RiskQuestionnaireVersion.Starting(7);

        var assessment = RiskProfileAssessment.Record(version, 11, Choices(Kiri), Day, null, null, "  By phone. ", 5, At);

        assessment.PublicId.ShouldNotBe(Guid.Empty);
        (assessment.TenantId, assessment.CustomerId, assessment.StatedOn).ShouldBe((7, 11, Day));
        (assessment.RecordedByUserId, assessment.RecordedAt).ShouldBe((5, At));
        assessment.Version.ShouldBeSameAs(version);
        assessment.Score.ShouldBe(21);
        assessment.ScoreProfile.Name.ShouldBe("Growth");
        assessment.Ceiling!.Name.ShouldBe("Conservative");
        assessment.CeilingFrom().ShouldBe([8]);
        assessment.WorkedOutProfile.Name.ShouldBe("Conservative");
        assessment.Profile.Name.ShouldBe("Conservative");
        (assessment.Reason, assessment.Note, assessment.IsWithdrawn).ShouldBe((null, "By phone.", false));
        (assessment.Departure(), assessment.AboveCeiling()).ShouldBe((RiskProfileDeparture.None, false));
        var answers = assessment.AnswersInOrder();
        answers.Select(row => (row.TenantId, row.Question.Number, row.Answer.Number)).ShouldBe(
            Kiri.Select((answer, index) => (7, index + 1, answer)));
        answers.ShouldAllBe(row => row.Question.Answers.Contains(row.Answer));
    }

    [TestCase("Balanced", "Balanced", RiskProfileDeparture.Higher, true)]
    [TestCase(" gROWTH ", "Growth", RiskProfileDeparture.Higher, true)]
    [TestCase("Defensive", "Defensive", RiskProfileDeparture.Lower, false)]
    public void AnotherProfile_IsSetWithAReason_InEitherDirection(
        string profile, string stored, RiskProfileDeparture departure, bool aboveCeiling)
    {
        var assessment = Record(Kiri, profile, $"  {Reason} ");

        (assessment.Profile.Name, assessment.WorkedOutProfile.Name, assessment.Reason).ShouldBe((stored, "Conservative", Reason));
        (assessment.Departure(), assessment.AboveCeiling()).ShouldBe((departure, aboveCeiling));
    }

    [Test]
    public void WithNoCeiling_AHigherProfile_IsNotAboveOne()
    {
        var assessment = Record(Riley, "Aggressive", Reason);

        assessment.Ceiling.ShouldBeNull();
        assessment.CeilingFrom().ShouldBeEmpty();
        (assessment.Departure(), assessment.AboveCeiling()).ShouldBe((RiskProfileDeparture.Higher, false));
    }

    [Test]
    public void AProfileThatNoSumGives_IsSetWithAReason()
    {
        var version = RiskQuestionnaireVersion.Write(7, 2, Of());

        var assessment = RiskProfileAssessment.Record(version, 11, Choices(3, 2), Day, "Aggressive", Reason, null, 5, At);

        (assessment.WorkedOutProfile.Name, assessment.Profile.Name, assessment.Profile.ScoreFrom).ShouldBe(
            ("Growth", "Aggressive", null));
    }

    [Test]
    public void TheWorkedOutProfileNamed_IsNoDeparture_AndTakesNoReason()
    {
        Record(Kiri, "conservative", null).Departure().ShouldBe(RiskProfileDeparture.None);

        Refused(Kiri, "conservative", Reason).ShouldBe([("Reason", ReasonMessage)]);
        Refused(Kiri, null, Reason).ShouldBe([("Reason", ReasonMessage)]);
        Refused(Kiri, null, "").ShouldBe([("Reason", ReasonMessage)]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ADepartureWithNoReason_IsRefused(string? reason)
    {
        Refused(Kiri, "Balanced", reason).ShouldBe([("Reason", ReasonMessage)]);
    }

    [Test]
    public void AReason_IsAtMost1000Characters()
    {
        Refused(Kiri, "Balanced", new string('x', 1000)).ShouldBeEmpty();
        Refused(Kiri, "Balanced", new string('x', 1001)).ShouldBe([("Reason", ReasonMessage)]);
    }

    [TestCase("Cautious")]
    [TestCase("")]
    public void AProfileThatIsNotOfTheVersion_IsRefused(string profile)
    {
        Refused(Kiri, profile, Reason).ShouldBe([("Profile", "Profile must be a risk profile of the questionnaire version.")]);
    }

    [Test]
    public void AnswersThatAreMissingDoubledOrForeign_AreRefused_AndARecordOfThemThrows()
    {
        const string message = "Answers must give one answer of the version to each of its questions.";
        var version = RiskQuestionnaireVersion.Starting(7);
        var doubled = Choices(Kiri);
        doubled[9] = new RiskAnswerChoice(9, 1);
        foreach (var answers in new[] { Choices(Kiri[..9]), doubled, Choices([.. Kiri[..9], 4]) })
        {
            RiskProfileAssessment.Refusals(version, answers, null, null)
                .Select(refusal => (refusal.Field, refusal.Message)).ShouldBe([("Answers", message)]);
            Should.Throw<DomainException>(() =>
                RiskProfileAssessment.Record(version, 11, answers, Day, null, null, null, 5, At)).Message.ShouldBe(message);
        }
    }

    [Test]
    public void ANote_IsAtMost1000Characters_AndAnEmptyOneIsNone()
    {
        RiskProfileAssessment With(string? note) => RiskProfileAssessment.Record(
            RiskQuestionnaireVersion.Starting(7), 11, Choices(Riley), Day, null, null, note, 5, At);

        With("  ").Note.ShouldBeNull();
        With(new string('x', 1000)).Note.ShouldBe(new string('x', 1000));
        Should.Throw<DomainException>(() => With(new string('x', 1001)));
    }

    [Test]
    public void AWithdrawal_KeepsTheAssessment_WithWhoWhenAndWhy_AndIsMadeOnce()
    {
        var assessment = Record(Kiri, "Balanced", Reason);

        assessment.Withdraw(6, At.AddHours(1), "  Recorded for the wrong Customer. ");

        assessment.IsWithdrawn.ShouldBeTrue();
        (assessment.WithdrawnByUserId, assessment.WithdrawnAt, assessment.WithdrawalNote).ShouldBe(
            (6, At.AddHours(1), "Recorded for the wrong Customer."));
        (assessment.Profile.Name, assessment.Reason, assessment.Score).ShouldBe(("Balanced", Reason, 21));
        Should.Throw<DomainException>(() => assessment.Withdraw(5, At.AddHours(2), "Again")).Message
            .ShouldBe("The assessment is withdrawn already.");
        assessment.WithdrawnByUserId.ShouldBe(6);
    }

    [Test]
    public void AWithdrawal_NeedsANoteOfAtMost1000Characters()
    {
        foreach (var note in new[] { null, "", "  ", new string('x', 1001) })
        {
            var assessment = Record(Riley, null, null);
            Should.Throw<DomainException>(() => assessment.Withdraw(6, At, note)).Message
                .ShouldBe("Note is required and must be at most 1000 characters.");
            assessment.IsWithdrawn.ShouldBeFalse();
        }
    }

    private static RiskProfileAssessment Record(int[] answers, string? profile, string? reason) =>
        RiskProfileAssessment.Record(
            RiskQuestionnaireVersion.Starting(7), 11, Choices(answers), Day, profile, reason, null, 5, At);

    private static List<(string, string)> Refused(int[] answers, string? profile, string? reason) =>
        RiskProfileAssessment.Refusals(RiskQuestionnaireVersion.Starting(7), Choices(answers), profile, reason)
            .Select(refusal => (refusal.Field, refusal.Message)).ToList();
}
