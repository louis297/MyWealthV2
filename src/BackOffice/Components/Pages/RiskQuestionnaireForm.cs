namespace MyWealthV2.BackOffice.Components.Pages;

/// <summary>A risk profile of the form. An answer names its ceiling by the row, so a rename follows.</summary>
public sealed class RiskProfileRow
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    /// <summary>The lowest score that gives the profile, or null for one that only a person sets.</summary>
    public int? ScoreFrom { get; set; }
}

/// <summary>An answer of a question of the form. It keeps both values, and the kind of its question says which one
/// counts.</summary>
public sealed class RiskAnswerRow
{
    private RiskProfileRow? _ceiling;

    public string Text { get; set; } = "";

    public int? Score { get; set; }

    public RiskProfileRow? Ceiling
    {
        get => _ceiling;
        set
        {
            _ceiling = value;
            CeilingTakenOff = false;
        }
    }

    /// <summary>BO-A9: the profile it named was removed, and no other was chosen since.</summary>
    public bool CeilingTakenOff { get; private set; }

    internal void TakeCeilingOff()
    {
        Ceiling = null;
        CeilingTakenOff = true;
    }
}

/// <summary>A question of the form with its answers, and the answer chosen in the try-out.</summary>
public sealed class RiskQuestionCard
{
    public const int MinAnswers = 2;
    public const int MaxAnswers = 6;

    public static readonly IReadOnlyList<string> Kinds = [RiskQuestionItem.Tolerance, RiskQuestionItem.Capacity];

    private readonly List<RiskAnswerRow> _answers;

    internal RiskQuestionCard(IEnumerable<RiskAnswerRow> answers) => _answers = answers.ToList();

    public string Kind { get; set; } = RiskQuestionItem.Tolerance;

    public bool CountsTowardsTheScore => Kind == RiskQuestionItem.Tolerance;

    public string Text { get; set; } = "";

    public IReadOnlyList<RiskAnswerRow> Answers => _answers;

    /// <summary>The answer chosen under "Try answers", or null.</summary>
    public RiskAnswerRow? Tried { get; set; }

    public bool CanAddAnswer => _answers.Count < MaxAnswers;

    public bool CanRemoveAnswer => _answers.Count > MinAnswers;

    public void AddAnswer()
    {
        if (CanAddAnswer)
        {
            _answers.Add(new RiskAnswerRow());
        }
    }

    public void RemoveAnswer(RiskAnswerRow answer)
    {
        if (CanRemoveAnswer && _answers.Remove(answer) && Tried == answer)
        {
            Tried = null;
        }
    }
}

/// <summary>A portfolio with the risk profiles it names that a new version does not have.</summary>
public sealed record PortfolioWithDroppedNames(string Portfolio, IReadOnlyList<string> Names);

/// <summary>Back-office-advice "The form of a new version" (BO-A8 to BO-A10, BO-A12, BO-A13): the document, its moves and
/// limits, the checks the page makes itself, and the body.</summary>
public sealed class RiskQuestionnaireForm
{
    public const int NameLength = 100;
    public const int ProfileNameLength = 50;
    public const int DescriptionLength = 500;
    public const int QuestionTextLength = 300;
    public const int AnswerTextLength = 200;
    public const int MinProfiles = 2;
    public const int MaxProfiles = 10;
    public const int MaxQuestions = 40;

    public static readonly NumberLimits Score = new(0, 100, false);
    public static readonly NumberLimits ScoreFrom = new(0, 4000, true);

    private readonly List<RiskProfileRow> _profiles;
    private readonly List<RiskQuestionCard> _questions;

    private RiskQuestionnaireForm(RiskQuestionnaireItem current)
    {
        Replaces = current.Version;
        _profiles = current.Profiles
            .Select(profile => new RiskProfileRow
            {
                Name = profile.Name, Description = profile.Description ?? "", ScoreFrom = profile.ScoreFrom
            })
            .ToList();
        _questions = current.Questions
            .Select(question => new RiskQuestionCard(question.Answers.Select(answer => new RiskAnswerRow
            {
                Text = answer.Text, Score = answer.Score, Ceiling = _profiles.Find(profile => IsSame(profile.Name, answer.Ceiling))
            }))
            {
                Kind = question.Kind, Text = question.Text
            })
            .ToList();
    }

    /// <summary>The number of the version the form was read from.</summary>
    public int Replaces { get; }

    /// <summary>It starts empty: the name of the version before is not carried over.</summary>
    public string Name { get; set; } = "";

    /// <summary>From the least risk to the most.</summary>
    public IReadOnlyList<RiskProfileRow> Profiles => _profiles;

    public IReadOnlyList<RiskQuestionCard> Questions => _questions;

    public static RiskQuestionnaireForm From(RiskQuestionnaireItem current) => new(current);

    public bool CanAddProfile => _profiles.Count < MaxProfiles;

    public bool CanRemoveProfile => _profiles.Count > MinProfiles;

    public void AddProfile()
    {
        if (CanAddProfile)
        {
            _profiles.Add(new RiskProfileRow());
        }
    }

    /// <summary>BO-A9: every answer that named the profile has no ceiling from then, and says so.</summary>
    public void RemoveProfile(RiskProfileRow profile)
    {
        if (!CanRemoveProfile || !_profiles.Remove(profile))
        {
            return;
        }

        foreach (var answer in _questions.SelectMany(question => question.Answers).Where(answer => answer.Ceiling == profile))
        {
            answer.TakeCeilingOff();
        }
    }

    public bool CanMoveProfile(RiskProfileRow profile, int by) => CanMove(_profiles, profile, by);

    public void MoveProfile(RiskProfileRow profile, int by) => Move(_profiles, profile, by);

    public bool CanAddQuestion => _questions.Count < MaxQuestions;

    public bool CanRemoveQuestion => _questions.Count > 1;

    /// <summary>A card at the end that counts towards the score, with two empty answers.</summary>
    public void AddQuestion()
    {
        if (CanAddQuestion)
        {
            _questions.Add(new RiskQuestionCard([new RiskAnswerRow(), new RiskAnswerRow()]));
        }
    }

    public void RemoveQuestion(RiskQuestionCard question)
    {
        if (CanRemoveQuestion)
        {
            _questions.Remove(question);
        }
    }

    public bool CanMoveQuestion(RiskQuestionCard question, int by) => CanMove(_questions, question, by);

    public void MoveQuestion(RiskQuestionCard question, int by) => Move(_questions, question, by);

    public string? NameProblem => IsEmpty(Name) ? "Give this version a name." : null;

    public IReadOnlyList<string> ProfileProblems()
    {
        var problems = new List<string>();
        if (_profiles.Count is < MinProfiles or > MaxProfiles)
        {
            problems.Add("List 2 to 10 risk profiles.");
        }

        if (_profiles.Any(profile => IsEmpty(profile.Name)))
        {
            problems.Add("Give every risk profile a name.");
        }

        problems.AddRange(_profiles
            .Where(profile => !IsEmpty(profile.Name))
            .GroupBy(profile => profile.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => $"Two risk profiles have the name {group.Key}. Use each name once."));

        var scores = _profiles.Where(profile => profile.ScoreFrom is not null).Select(profile => profile.ScoreFrom!.Value).ToList();
        if (scores.Count == 0 || scores[0] != 0)
        {
            problems.Add("The first risk profile that has a score must start at 0.");
        }

        if (scores.Zip(scores.Skip(1)).Any(pair => pair.First >= pair.Second))
        {
            problems.Add("The scores must rise down the list.");
        }

        return problems;
    }

    /// <summary>What is wrong with the questions as a whole; <see cref="ProblemsOf"/> says it of one.</summary>
    public string? QuestionsProblem =>
        _questions.Any(question => question.CountsTowardsTheScore)
            ? null
            : "At least one question must count towards the score.";

    public static IReadOnlyList<string> ProblemsOf(RiskQuestionCard question)
    {
        var problems = new List<string>();
        if (IsEmpty(question.Text))
        {
            problems.Add("Give this question a text.");
        }

        if (question.Answers.Count is < RiskQuestionCard.MinAnswers or > RiskQuestionCard.MaxAnswers)
        {
            problems.Add("Give this question 2 to 6 answers.");
        }

        if (question.Answers.Any(answer => IsEmpty(answer.Text)))
        {
            problems.Add("Give every answer a text.");
        }

        if (question.CountsTowardsTheScore && question.Answers.Any(answer => answer.Score is null))
        {
            problems.Add("Give every answer a score.");
        }

        return problems;
    }

    /// <summary>BO-A10: the page does not send while one of its checks fails.</summary>
    public bool HasProblem =>
        NameProblem is not null || ProfileProblems().Count > 0 || QuestionsProblem is not null
        || _questions.Any(question => ProblemsOf(question).Count > 0);

    /// <summary>BO-A12: each portfolio that names a risk profile the form does not have, with those names, in the order of
    /// the list. Names are compared as the platform compares them: trimmed, and without regard to case.</summary>
    public IReadOnlyList<PortfolioWithDroppedNames> PortfoliosWithDroppedNames(IEnumerable<PortfolioItem> portfolios) =>
        portfolios
            .Select(portfolio => new PortfolioWithDroppedNames(
                portfolio.Name,
                (portfolio.SuitedProfiles ?? [])
                    .Select(suited => suited.Name)
                    .Where(name => !_profiles.Exists(profile => IsSame(profile.Name, name)))
                    .ToList()))
            .Where(portfolio => portfolio.Names.Count > 0)
            .ToList();

    /// <summary>BO-A13: the whole document. An answer carries the value of the kind of its question only.</summary>
    public RiskQuestionnaireInput ToBody() => new(
        Name.Trim(),
        _profiles.Select(profile => new RiskProfileItem(
            profile.Name.Trim(),
            IsEmpty(profile.Description) ? null : profile.Description.Trim(),
            ScoreFrom.Clamp(profile.ScoreFrom))).ToList(),
        _questions.Select(question => new RiskQuestionInput(
            question.Kind,
            question.Text.Trim(),
            question.Answers.Select(answer => question.CountsTowardsTheScore
                ? new RiskAnswerInput(answer.Text.Trim(), Score.Clamp(answer.Score), null)
                : new RiskAnswerInput(answer.Text.Trim(), null, answer.Ceiling?.Name.Trim())).ToList())).ToList(),
        Replaces);

    private static bool IsEmpty(string? text) => string.IsNullOrWhiteSpace(text);

    private static bool IsSame(string name, string? other) =>
        string.Equals(name.Trim(), other?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static bool CanMove<T>(List<T> rows, T row, int by) =>
        rows.IndexOf(row) is >= 0 and var index && index + by >= 0 && index + by < rows.Count;

    private static void Move<T>(List<T> rows, T row, int by)
    {
        if (!CanMove(rows, row, by))
        {
            return;
        }

        var index = rows.IndexOf(row);
        rows.RemoveAt(index);
        rows.Insert(index + by, row);
    }
}
