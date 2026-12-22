extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using BackOfficeHost::MyWealthV2.BackOffice.Components.Pages;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>Back-office-advice "The form of a new version" (BO-A8 to BO-A10, BO-A12, BO-A13).</summary>
public class RiskQuestionnaireFormTests
{
    private static RiskQuestionnaireForm WrittenForm()
    {
        var form = RiskQuestionnaireForm.From(RiskQuestionnaireDocuments.Written());
        form.Profiles.Count.ShouldBe(4);
        form.Questions.Count.ShouldBe(4);
        return form;
    }

    private static RiskQuestionnaireForm NamedForm()
    {
        var form = WrittenForm();
        form.Name = "Our questions of 2027";
        form.HasProblem.ShouldBeFalse();
        return form;
    }

    /// <summary>BO-A8: the content of the current version and an empty name.</summary>
    [Test]
    public void TheForm_StartsWithTheContentOfTheVersion_AndNoName()
    {
        var form = WrittenForm();

        form.Name.ShouldBe("");
        form.Replaces.ShouldBe(3);
        form.Profiles.Select(profile => (profile.Name, profile.Description, profile.ScoreFrom)).ShouldBe(
        [
            ("Cash only", "For money that is needed soon.", (int?)null), ("Steady", "", 0), ("Middle", "Some falls in value.", 5),
            ("Bold", "Large falls in value.", 11)
        ]);
        form.Questions.Select(question => (question.Kind, question.Text)).ShouldBe(
        [
            ("Capacity", "When is the money needed?"), ("Tolerance", "How do you feel about a fall?"),
            ("Tolerance", "What did you do in the last one?"), ("Capacity", "Do you live on this money?")
        ]);
        form.Questions[1].Answers.Select(answer => (answer.Text, answer.Score)).ShouldBe([("Bad", (int?)0), ("Neither", 4), ("Fine", 9)]);
        form.Questions[0].Answers.Select(answer => answer.Ceiling).ShouldBe([form.Profiles[0], form.Profiles[1], null]);
    }

    /// <summary>BO-A8: 2 to 10 profiles, in the order they are moved to.</summary>
    [Test]
    public void Profiles_AreAddedRemovedAndMoved_WithinTheirLimits()
    {
        var form = WrittenForm();

        form.CanMoveProfile(form.Profiles[0], -1).ShouldBeFalse();
        form.CanMoveProfile(form.Profiles[3], 1).ShouldBeFalse();
        form.MoveProfile(form.Profiles[0], -1);
        form.MoveProfile(form.Profiles[3], -1);
        form.MoveProfile(form.Profiles[0], 1);
        form.Profiles.Select(profile => profile.Name).ShouldBe(["Steady", "Cash only", "Bold", "Middle"]);

        while (form.CanAddProfile)
            form.AddProfile();
        form.Profiles.Count.ShouldBe(10);
        (form.Profiles[9].Name, form.Profiles[9].Description, form.Profiles[9].ScoreFrom).ShouldBe(("", "", (int?)null));
        form.AddProfile();
        form.Profiles.Count.ShouldBe(10);

        while (form.CanRemoveProfile)
            form.RemoveProfile(form.Profiles[^1]);
        form.RemoveProfile(form.Profiles[0]);
        form.Profiles.Select(profile => profile.Name).ShouldBe(["Steady", "Cash only"]);
    }

    /// <summary>BO-A8: 1 to 40 questions; a new one counts towards the score and has two empty answers.</summary>
    [Test]
    public void Questions_AreAddedRemovedAndMoved_WithinTheirLimits()
    {
        var form = WrittenForm();

        form.CanMoveQuestion(form.Questions[0], -1).ShouldBeFalse();
        form.CanMoveQuestion(form.Questions[3], 1).ShouldBeFalse();
        form.MoveQuestion(form.Questions[3], -1);
        form.Questions.Select(question => question.Text).ShouldBe(
            ["When is the money needed?", "How do you feel about a fall?", "Do you live on this money?", "What did you do in the last one?"]);

        while (form.CanAddQuestion)
            form.AddQuestion();
        form.Questions.Count.ShouldBe(40);
        var added = form.Questions[^1];
        (added.Kind, added.Text, added.Answers.Count).ShouldBe(("Tolerance", "", 2));
        added.Answers.ShouldAllBe(answer => answer.Text == "" && answer.Score == null && answer.Ceiling == null);
        form.AddQuestion();
        form.Questions.Count.ShouldBe(40);

        while (form.CanRemoveQuestion)
            form.RemoveQuestion(form.Questions[^1]);
        form.RemoveQuestion(form.Questions[0]);
        form.Questions.Select(question => question.Text).ShouldBe(["When is the money needed?"]);
    }

    /// <summary>BO-A8: 2 to 6 answers.</summary>
    [Test]
    public void Answers_AreAddedAndRemoved_WithinTheirLimits()
    {
        var question = WrittenForm().Questions[1];

        while (question.CanAddAnswer)
            question.AddAnswer();
        question.AddAnswer();
        question.Answers.Count.ShouldBe(6);

        while (question.CanRemoveAnswer)
            question.RemoveAnswer(question.Answers[0]);
        question.RemoveAnswer(question.Answers[0]);
        question.Answers.Count.ShouldBe(2);
    }

    /// <summary>BO-A9: a rename follows into every ceiling, on the screen and in the document.</summary>
    [Test]
    public void ARenamedProfile_IsRenamedInEveryCeiling()
    {
        var form = NamedForm();

        form.Profiles[1].Name = " Calm ";

        form.Questions[0].Answers[1].Ceiling!.Name.ShouldBe(" Calm ");
        form.HasProblem.ShouldBeFalse();
        var body = form.ToBody();
        body.Profiles[1].Name.ShouldBe("Calm");
        body.Questions[0].Answers.Select(answer => answer.Ceiling).ShouldBe(["Cash only", "Calm", null]);
        body.Questions[3].Answers.Select(answer => answer.Ceiling).ShouldBe(["Calm", "Middle", null]);
    }

    /// <summary>BO-A9: the answers that named a removed profile have no ceiling and say so, until another one is
    /// chosen.</summary>
    [Test]
    public void ARemovedProfile_LeavesNoCeiling_AndTheAnswerSaysSo()
    {
        var form = NamedForm();
        var soon = form.Questions[0].Answers[1];
        var yes = form.Questions[3].Answers[0];

        form.RemoveProfile(form.Profiles[1]);

        (soon.Ceiling, soon.CeilingTakenOff).ShouldBe((null, true));
        (yes.Ceiling, yes.CeilingTakenOff).ShouldBe((null, true));
        form.Questions[0].Answers[0].CeilingTakenOff.ShouldBeFalse();
        form.Questions[0].Answers[2].CeilingTakenOff.ShouldBeFalse();
        soon.Ceiling = form.Profiles[0];
        soon.CeilingTakenOff.ShouldBeFalse();
    }

    /// <summary>BO-A9: the kind of a question decides which value of its answers is sent.</summary>
    [Test]
    public void TheKindOfAQuestion_DecidesWhatItsAnswersCarry()
    {
        var form = NamedForm();
        form.Questions[1].Kind = RiskQuestionItem.Capacity;
        form.Questions[1].Answers[0].Ceiling = form.Profiles[2];

        var body = form.ToBody();

        body.Questions[1].Kind.ShouldBe("Capacity");
        body.Questions[1].Answers.ShouldBe(
            [new RiskAnswerInput("Bad", null, "Middle"), new RiskAnswerInput("Neither", null, null), new RiskAnswerInput("Fine", null, null)]);
        body.Questions[2].Answers.ShouldBe([new RiskAnswerInput("Sold", 1, null), new RiskAnswerInput("Kept", 6, null)]);

        // The scores are kept, so that a change of the kind and back loses nothing.
        form.Questions[1].Kind = RiskQuestionItem.Tolerance;
        form.ToBody().Questions[1].Answers.Select(answer => answer.Score).ShouldBe([0, 4, 9]);
    }

    /// <summary>BO-A10: a name.</summary>
    [TestCase("")]
    [TestCase("   ")]
    public void NoName_IsSaid(string name)
    {
        var form = NamedForm();

        form.Name = name;

        form.NameProblem.ShouldBe("Give this version a name.");
        form.HasProblem.ShouldBeTrue();
    }

    /// <summary>BO-A10: names used once, a first score of 0 and rising scores.</summary>
    [Test]
    public void WhatIsWrongWithTheProfiles_IsSaid()
    {
        Problems(form => form.Profiles[0].Name = " ").ShouldBe(["Give every risk profile a name."]);
        Problems(form => form.Profiles[3].Name = "steady ").ShouldBe(["Two risk profiles have the name Steady. Use each name once."]);
        Problems(form => form.Profiles[1].ScoreFrom = 1).ShouldBe(["The first risk profile that has a score must start at 0."]);
        Problems(form => form.Profiles[1].ScoreFrom = null).ShouldBe(["The first risk profile that has a score must start at 0."]);
        Problems(form => form.Profiles[3].ScoreFrom = 5).ShouldBe(["The scores must rise down the list."]);
        Problems(form => form.MoveProfile(form.Profiles[3], -1)).ShouldBe(["The scores must rise down the list."]);
        Problems(form =>
        {
            foreach (var profile in form.Profiles)
                profile.ScoreFrom = null;
        }).ShouldBe(["The first risk profile that has a score must start at 0."]);

        static IReadOnlyList<string> Problems(Action<RiskQuestionnaireForm> change)
        {
            var form = NamedForm();
            change(form);
            form.HasProblem.ShouldBeTrue();
            return form.ProfileProblems();
        }
    }

    /// <summary>BO-A10: at least one question that counts, and a text and a score where they are needed.</summary>
    [Test]
    public void WhatIsWrongWithTheQuestions_IsSaid_AtTheQuestion()
    {
        var form = NamedForm();
        form.Questions[1].Text = "";
        form.Questions[1].Answers[2].Text = " ";
        form.Questions[1].Answers[0].Score = null;
        form.AddQuestion();

        RiskQuestionnaireForm.ProblemsOf(form.Questions[0]).ShouldBeEmpty();
        RiskQuestionnaireForm.ProblemsOf(form.Questions[1])
            .ShouldBe(["Give this question a text.", "Give every answer a text.", "Give every answer a score."]);
        RiskQuestionnaireForm.ProblemsOf(form.Questions[4])
            .ShouldBe(["Give this question a text.", "Give every answer a text.", "Give every answer a score."]);
        form.HasProblem.ShouldBeTrue();
        form.QuestionsProblem.ShouldBeNull();

        var none = NamedForm();
        foreach (var question in none.Questions)
            question.Kind = RiskQuestionItem.Capacity;
        none.QuestionsProblem.ShouldBe("At least one question must count towards the score.");
        none.HasProblem.ShouldBeTrue();
    }

    /// <summary>BO-A13: the whole document, trimmed, with the number of the version it replaces.</summary>
    [Test]
    public void TheDocument_IsWhole_WithTheVersionItReplaces()
    {
        var form = NamedForm();
        form.Name = "  Our questions of 2027 ";
        form.Profiles[2].Description = "  ";

        var body = form.ToBody();

        (body.Name, body.Replaces).ShouldBe(("Our questions of 2027", 3));
        body.Profiles.ShouldBe(
        [
            new RiskProfileItem("Cash only", "For money that is needed soon.", null), new RiskProfileItem("Steady", null, 0),
            new RiskProfileItem("Middle", null, 5), new RiskProfileItem("Bold", "Large falls in value.", 11)
        ]);
        body.Questions.Select(question => (question.Kind, question.Text, question.Answers.Count)).ShouldBe(
        [
            ("Capacity", "When is the money needed?", 3), ("Tolerance", "How do you feel about a fall?", 3),
            ("Tolerance", "What did you do in the last one?", 2), ("Capacity", "Do you live on this money?", 3)
        ]);
    }

    /// <summary>BO-A12: each portfolio with the names it would lose; names are compared without regard to case.</summary>
    [Test]
    public void ThePortfoliosThatNameADroppedProfile_AreListed()
    {
        var form = NamedForm();
        PortfolioItem[] portfolios =
        [
            new(Guid.NewGuid(), "Income", [new("STEADY", true)]),
            new(Guid.NewGuid(), "Growth 80/20", [new("Middle", true), new("Bold", true), new("Gone before", false)]),
            new(Guid.NewGuid(), "Not stated", [])
        ];

        form.PortfoliosWithDroppedNames(portfolios.Take(1)).ShouldBeEmpty();

        form.Profiles[2].Name = "Centre";
        form.RemoveProfile(form.Profiles[3]);
        var dropped = form.PortfoliosWithDroppedNames(portfolios).ShouldHaveSingleItem();

        dropped.Portfolio.ShouldBe("Growth 80/20");
        dropped.Names.ShouldBe(["Middle", "Bold", "Gone before"]);
    }
}
