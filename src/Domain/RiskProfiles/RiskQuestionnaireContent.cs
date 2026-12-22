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
    public static RiskQuestionnaireContent Starting { get; } = new(
        "Starting example",
        [
            new RiskProfileEntry("Defensive", "Wants the value of the money to stay steady, and accepts low growth for that.", 0),
            new RiskProfileEntry("Conservative", "Accepts small falls in value for a little more growth.", 6),
            new RiskProfileEntry("Balanced", "Accepts some falls in value for moderate growth over time.", 12),
            new RiskProfileEntry("Growth", "Accepts large falls in value in some years for higher growth over a long time.", 18),
            new RiskProfileEntry("Aggressive", "Accepts very large falls in value in some years for the highest growth over a long time.", 24)
        ],
        [
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "What matters most to you for this money?",
                [
                    Scored("That its value does not go down", 0),
                    Scored("That its value stays fairly steady, with a little growth", 1),
                    Scored("Steady value and growth, about equally", 2),
                    Scored("Growth, even with large ups and downs in some years", 3),
                    Scored("The most growth, however large the ups and downs", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "Over one year, how far could the value of your investments fall before you would want to change them?",
                [
                    Scored("I would want to change them after any fall", 0),
                    Scored("After a fall of about 5%", 1),
                    Scored("After a fall of about 10%", 2),
                    Scored("After a fall of about 20%", 3),
                    Scored("A fall in one year would not make me change them", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "Think of a time when investments you held fell in value by a tenth or more. What did you do?",
                [
                    Scored("I sold all or most of them", 0),
                    Scored("I sold some of them", 1),
                    Scored("That has not happened to me", 2),
                    Scored("I kept them", 3),
                    Scored("I bought more", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "For how long have you held shares, or funds that hold shares?",
                [
                    Scored("Never", 0),
                    Scored("For less than 3 years", 1),
                    Scored("For 3 to 10 years", 3),
                    Scored("For more than 10 years", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "How much do you know about how shares and funds rise and fall in value?",
                [
                    Scored("Nothing", 0),
                    Scored("A little", 1),
                    Scored("A fair amount", 3),
                    Scored("A lot", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "How do you feel when the value of your investments goes up and down?",
                [
                    Scored("Worried. I would rather it did not move", 0),
                    Scored("Uneasy, but I can live with small moves", 1),
                    Scored("Calm. Ups and downs are part of investing", 3),
                    Scored("Interested. A fall can be a time to buy", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Tolerance,
                "Which would you regret more?",
                [
                    Scored("Losing some of the money I put in", 0),
                    Scored("Both about the same", 2),
                    Scored("Missing growth I could have had", 4)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Capacity,
                "When do you expect to start spending most of this money?",
                [
                    Capped("Within 3 years", "Defensive"),
                    Capped("In 3 to 5 years", "Conservative"),
                    Capped("In 5 to 10 years", "Balanced"),
                    Capped("In 10 years or more", null)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Capacity,
                "Will you need to take money out of these investments regularly to live on?",
                [
                    Capped("Yes, for a large part of what I spend", "Conservative"),
                    Capped("Yes, for a small part of what I spend", "Balanced"),
                    Capped("No", null)
                ]),
            new RiskQuestionEntry(
                RiskQuestionKind.Capacity,
                "If these investments lost a third of their value and took years to come back, what would that mean for you?",
                [
                    Capped("I could not pay for things I need", "Defensive"),
                    Capped("I would have to cut back, or put off plans that matter to me", "Balanced"),
                    Capped("It would not change how I live", null)
                ])
        ]);

    /// <summary>R8 to R10: what of the shape cannot be stored, each key once; empty when it can.</summary>
    public IReadOnlyList<RiskProfileRefusal> Refusals()
    {
        var refusals = new List<RiskProfileRefusal>();
        if (!HasLength(Name, NameMaxLength))
        {
            refusals.Add(new RiskProfileRefusal(nameof(Name), NameMessage));
        }

        if (!AreProfiles())
        {
            refusals.Add(new RiskProfileRefusal(nameof(Profiles), ProfilesMessage));
        }

        if (!AreQuestions())
        {
            refusals.Add(new RiskProfileRefusal(nameof(Questions), QuestionsMessage));
        }

        return refusals;
    }

    /// <summary>A text trimmed, or <c>null</c> when nothing is left.</summary>
    public static string? Normalise(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private bool AreProfiles()
    {
        if (Profiles.Count is < MinProfiles or > MaxProfiles
            || Profiles.Any(profile => !HasLength(profile.Name, ProfileNameMaxLength)
                                       || Normalise(profile.Description) is { Length: > DescriptionMaxLength })
            || ProfileNames().Count != Profiles.Count)
        {
            return false;
        }

        // The first that has one is 0 and the values rise, so none is below 0.
        var values = Profiles.Where(profile => profile.ScoreFrom is not null).Select(profile => profile.ScoreFrom!.Value).ToList();
        return values.Count > 0
               && values[0] == 0
               && values[^1] <= MaxScoreFrom
               && values.Zip(values.Skip(1)).All(pair => pair.First < pair.Second);
    }

    private bool AreQuestions()
    {
        var names = ProfileNames();
        return Questions.Count is > 0 and <= MaxQuestions
               && Questions.Any(question => question.Kind == RiskQuestionKind.Tolerance)
               && Questions.All(question =>
                   HasLength(question.Text, QuestionTextMaxLength)
                   && question.Answers.Count is >= MinAnswers and <= MaxAnswers
                   && question.Answers.All(answer => HasLength(answer.Text, AnswerTextMaxLength) && question.Kind switch
                   {
                       RiskQuestionKind.Tolerance => answer is { Score: >= 0 and <= MaxScore, Ceiling: null },
                       RiskQuestionKind.Capacity => answer.Score is null
                                                    && (answer.Ceiling is null || names.Contains(answer.Ceiling.Trim())),
                       _ => false
                   }));
    }

    /// <summary>The names of the profiles of this document, each once, without regard to case.</summary>
    private HashSet<string> ProfileNames() =>
        Profiles.Select(profile => Normalise(profile.Name)).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool HasLength(string? text, int longest) => Normalise(text) is { } value && value.Length <= longest;

    private static RiskAnswerEntry Scored(string text, int score) => new(text, score, null);

    private static RiskAnswerEntry Capped(string text, string? ceiling) => new(text, null, ceiling);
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
