namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A risk profile of the form. Written by the next step.</summary>
public sealed class RiskProfileRow
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public int? ScoreFrom { get; set; }
}

/// <summary>An answer of a question of the form. Written by the next step.</summary>
public sealed class RiskAnswerRow
{
    public string Text { get; set; } = "";

    public int? Score { get; set; }

    public RiskProfileRow? Ceiling { get; set; }

    public bool CeilingTakenOff => false;
}

/// <summary>A question of the form. Written by the next step.</summary>
public sealed class RiskQuestionCard
{
    public string Kind { get; set; } = "";

    public string Text { get; set; } = "";

    public IReadOnlyList<RiskAnswerRow> Answers => [];

    public bool CanAddAnswer => false;

    public bool CanRemoveAnswer => false;

    public void AddAnswer()
    {
    }

    public void RemoveAnswer(RiskAnswerRow answer)
    {
    }
}

/// <summary>Back-office-advice "The form of a new version" (BO-A8 to BO-A10, BO-A13). Written by the next step.</summary>
public sealed class RiskQuestionnaireForm
{
    public int Replaces => 0;

    public string Name { get; set; } = "";

    public IReadOnlyList<RiskProfileRow> Profiles => [];

    public IReadOnlyList<RiskQuestionCard> Questions => [];

    public bool CanAddProfile => false;

    public bool CanRemoveProfile => false;

    public bool CanAddQuestion => false;

    public bool CanRemoveQuestion => false;

    public string? NameProblem => null;

    public string? QuestionsProblem => null;

    public bool HasProblem => false;

    public static RiskQuestionnaireForm From(RiskQuestionnaireItem current) => new();

    public static IReadOnlyList<string> ProblemsOf(RiskQuestionCard question) => [];

    public IReadOnlyList<string> ProfileProblems() => [];

    public void AddProfile()
    {
    }

    public void RemoveProfile(RiskProfileRow profile)
    {
    }

    public bool CanMoveProfile(RiskProfileRow profile, int by) => false;

    public void MoveProfile(RiskProfileRow profile, int by)
    {
    }

    public void AddQuestion()
    {
    }

    public void RemoveQuestion(RiskQuestionCard question)
    {
    }

    public bool CanMoveQuestion(RiskQuestionCard question, int by) => false;

    public void MoveQuestion(RiskQuestionCard question, int by)
    {
    }

    public RiskQuestionnaireInput ToBody() => new("", [], [], 0);
}
