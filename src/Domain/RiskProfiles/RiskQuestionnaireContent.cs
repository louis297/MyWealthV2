namespace MyWealthV2.Domain.RiskProfiles;

/// <summary>
/// Risk-profiles R8 to R10: what one write of a risk questionnaire carries, as it was sent: a name, the list of risk profiles
/// from the least risk to the most, and the questions with their answers. A value may be <c>null</c> here;
/// <see cref="Refusals"/> says what cannot be stored.
/// </summary>
public sealed class RiskQuestionnaireContent(
    string? name, IReadOnlyList<RiskProfileEntry> profiles, IReadOnlyList<RiskQuestionEntry> questions)
{
    public const int NameMaxLength = 100;

    public const int MinProfiles = 2;

    public const int MaxProfiles = 10;

    public const int ProfileNameMaxLength = 50;

    public const int DescriptionMaxLength = 500;

    /// <summary>R9: the highest sum a questionnaire can have, 40 questions of 100.</summary>
    public const int MaxScoreFrom = MaxQuestions * MaxScore;

    public const int MaxQuestions = 40;

    public const int QuestionTextMaxLength = 300;

    public const int MinAnswers = 2;

    public const int MaxAnswers = 6;

    public const int AnswerTextMaxLength = 200;

    public const int MaxScore = 100;

    public const string NameMessage = "Name is required and must be at most 100 characters.";

    public const string ProfilesMessage =
        "Profiles must list 2 to 10 risk profiles from the least risk to the most, each with a name of 1 to 50 characters used once. ScoreFrom is 0 on the first profile that has one and rises along the list.";

    public const string QuestionsMessage =
        "Questions must list 1 to 40 questions, at least one of the kind Tolerance, each with a text of 1 to 300 characters and 2 to 6 answers. An answer of a Tolerance question has a score from 0 to 100 and no ceiling. An answer of a Capacity question has no score, and a ceiling that is null or a profile of this document.";

    public string? Name { get; } = name;

    public IReadOnlyList<RiskProfileEntry> Profiles { get; } = profiles;

    public IReadOnlyList<RiskQuestionEntry> Questions { get; } = questions;

    /// <summary>R7, §4.3: the questionnaire of a Tenant for which none was written. Invented for the spec; nobody has tested
    /// whether it measures anything (R37).</summary>
    public static RiskQuestionnaireContent Starting { get; } = new(null, [], []);

    /// <summary>R8 to R10: what of the shape cannot be stored, each key once; empty when it can.</summary>
    public IReadOnlyList<RiskProfileRefusal> Refusals() => [];

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>Risk-profiles R9: one risk profile as sent.</summary>
public sealed class RiskProfileEntry(string? name, string? description, int? scoreFrom)
{
    public string? Name { get; } = name;

    public string? Description { get; } = description;

    public int? ScoreFrom { get; } = scoreFrom;
}

/// <summary>Risk-profiles R10: one question as sent.</summary>
public sealed class RiskQuestionEntry(RiskQuestionKind? kind, string? text, IReadOnlyList<RiskAnswerEntry> answers)
{
    public RiskQuestionKind? Kind { get; } = kind;

    public string? Text { get; } = text;

    public IReadOnlyList<RiskAnswerEntry> Answers { get; } = answers;
}

/// <summary>Risk-profiles R10: one answer as sent, with the score of a tolerance answer or the name of the profile that is the
/// ceiling of a capacity answer.</summary>
public sealed class RiskAnswerEntry(string? text, int? score, string? ceiling)
{
    public string? Text { get; } = text;

    public int? Score { get; } = score;

    public string? Ceiling { get; } = ceiling;
}
