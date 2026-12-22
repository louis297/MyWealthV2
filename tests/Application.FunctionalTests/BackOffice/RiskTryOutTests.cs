extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice "Try answers" (BO-A11). The Back Office works the outcome out with its own copy of
/// risk-profiles R15 to R18; these tests hold it equal to <see cref="RiskQuestionnaireVersion.Outcome"/> for the version the
/// form would store.</summary>
public class RiskTryOutTests
{
    private const int Sets = 3000;

    [Test]
    public void TheOutcome_IsThatOfTheDomain_ForTheStartingQuestionnaire() =>
        GivesWhatTheDomainGives(RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Starting()));

    [Test]
    public void TheOutcome_IsThatOfTheDomain_ForAWrittenOne() =>
        GivesWhatTheDomainGives(RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Written()));

    /// <summary>The document in the form counts, not the version it was read from.</summary>
    [Test]
    public void TheOutcome_IsThatOfTheDomain_ForAChangedForm()
    {
        var form = RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Starting());
        form.RemoveProfile(form.Profiles[1]);
        form.Profiles[1].Name = "In the middle";
        form.Profiles[2].ScoreFrom = 20;
        form.MoveQuestion(form.Questions[9], -1);
        form.RemoveQuestion(form.Questions[0]);
        form.Questions[0].Kind = RiskQuestionItem.Capacity;
        form.Questions[0].Answers[0].Ceiling = form.Profiles[2];
        form.Questions[0].Answers[1].Ceiling = form.Profiles[0];

        GivesWhatTheDomainGives(form);
    }

    [Test]
    public void AnOutcome_NamesTheScoreItsProfileAndTheCeilingWithItsQuestions()
    {
        var form = RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Written());
        Try(form, 2, 3, 2, 1);

        var outcome = RiskTryOut.Outcome(form).ShouldNotBeNull();

        (outcome.Score, outcome.ScoreProfile, outcome.Ceiling, outcome.WorkedOutProfile).ShouldBe((15, "Bold", "Steady", "Steady"));
        outcome.CeilingFrom.ShouldBe([1, 4]);
        AdviceText.Questions(outcome.CeilingFrom).ShouldBe("questions 1 and 4");
    }

    /// <summary>Nothing is said until every question has an answer, or while the form cannot give one.</summary>
    [Test]
    public void ThereIsNoOutcome_WhileAnAnswerIsMissing_OrTheProfilesNeedAChange()
    {
        var form = RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Written());
        RiskTryOut.IsAnswered(form).ShouldBeFalse();
        RiskTryOut.Outcome(form).ShouldBeNull();

        Try(form, 3, 1, 1, 3);
        RiskTryOut.IsAnswered(form).ShouldBeTrue();
        RiskTryOut.Outcome(form).ShouldNotBeNull();

        form.Questions[1].Answers[0].Score = null;
        RiskTryOut.Outcome(form).ShouldBeNull();
        form.Questions[1].Answers[0].Score = 0;
        form.Profiles[1].ScoreFrom = 2;
        RiskTryOut.Outcome(form).ShouldBeNull();
        form.Profiles[1].ScoreFrom = 0;

        form.Questions[1].RemoveAnswer(form.Questions[1].Answers[0]);
        RiskTryOut.IsAnswered(form).ShouldBeFalse();
        RiskTryOut.Outcome(form).ShouldBeNull();
    }

    /// <summary>Many sets of answers, the same on every run: each gives what the domain gives for the document the form
    /// sends.</summary>
    private static void GivesWhatTheDomainGives(RiskQuestionnaireForm form)
    {
        form.Name = "Tried";
        form.HasProblem.ShouldBeFalse();
        var stored = RiskQuestionnaireVersion.Write(1, 9, Content(form.ToBody()));
        var random = new Random(20261223);
        var profiles = new HashSet<string>();
        for (var set = 0; set < Sets; set++)
        {
            var answers = form.Questions.Select(question => random.Next(question.Answers.Count) + 1).ToArray();
            Try(form, answers);

            var tried = RiskTryOut.Outcome(form).ShouldNotBeNull();

            var expected = stored.Outcome(answers.Select((answer, index) => new RiskAnswerChoice(index + 1, answer)).ToList());
            (tried.Score, tried.ScoreProfile, tried.Ceiling, tried.WorkedOutProfile)
                .ShouldBe((expected.Score, expected.ScoreProfile.Name, expected.Ceiling?.Name, expected.WorkedOutProfile.Name));
            tried.CeilingFrom.ShouldBe(expected.CeilingFrom);
            profiles.Add(tried.WorkedOutProfile);
        }

        profiles.Count.ShouldBeGreaterThan(1);
    }

    /// <summary>Chooses the answer with that number for each question, in order.</summary>
    private static void Try(RiskQuestionnaireForm form, params int[] answers)
    {
        for (var i = 0; i < answers.Length; i++)
            form.Questions[i].Tried = form.Questions[i].Answers[answers[i] - 1];
    }

    private static RiskQuestionnaireContent Content(RiskQuestionnaireInput body) => new(
        body.Name,
        body.Profiles.Select(profile => new RiskProfileEntry(profile.Name, profile.Description, profile.ScoreFrom)).ToList(),
        body.Questions.Select(question => new RiskQuestionEntry(
            Enum.Parse<RiskQuestionKind>(question.Kind),
            question.Text,
            question.Answers.Select(answer => new RiskAnswerEntry(answer.Text, answer.Score, answer.Ceiling)).ToList())).ToList());
}
