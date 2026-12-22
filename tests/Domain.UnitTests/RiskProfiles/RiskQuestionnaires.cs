using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Small questionnaires for the tests, after the body of risk-profiles §8.1.</summary>
internal static class RiskQuestionnaires
{
    /// <summary>The answers of risk-profiles §1.1 to the starting questionnaire: 19, Growth, no ceiling.</summary>
    public static readonly int[] Riley = [4, 4, 4, 4, 2, 3, 2, 4, 3, 3];

    /// <summary>§1.1: 21 and Growth; question 8 has the ceiling Conservative, the other two Balanced.</summary>
    public static readonly int[] Kiri = [4, 4, 4, 4, 3, 3, 2, 2, 2, 2];

    /// <summary>The answer to question 1, to question 2 and so on.</summary>
    public static List<RiskAnswerChoice> Choices(params int[] answers) =>
        answers.Select((answer, index) => new RiskAnswerChoice(index + 1, answer)).ToList();

    public static RiskQuestionnaireContent Of(
        string? name = "Risk questionnaire 2027",
        IReadOnlyList<RiskProfileEntry>? profiles = null,
        IReadOnlyList<RiskQuestionEntry>? questions = null) =>
        new(name, profiles ?? Profiles(), questions ?? [Tolerance(), Capacity()]);

    /// <summary>Defensive from 0, Balanced from 3, Growth from 6, and Aggressive, which no sum gives.</summary>
    public static RiskProfileEntry[] Profiles() =>
    [
        Profile("Defensive", 0), Profile("Balanced", 3), Profile("Growth", 6), Profile("Aggressive", null)
    ];

    public static RiskProfileEntry Profile(string? name, int? scoreFrom, string? description = null) =>
        new(name, description, scoreFrom);

    public static RiskQuestionEntry Tolerance(params int[] scores) => new(
        RiskQuestionKind.Tolerance,
        "What matters most to you for this money?",
        (scores.Length == 0 ? [0, 3, 6] : scores).Select((score, index) => Answer($"Answer {index + 1}", score)).ToList());

    /// <summary>A capacity question with one answer for each ceiling.</summary>
    public static RiskQuestionEntry Capacity(params string?[] ceilings) => new(
        RiskQuestionKind.Capacity,
        "When do you expect to start spending most of this money?",
        (ceilings.Length == 0 ? ["Defensive", null] : ceilings)
            .Select((ceiling, index) => Answer($"Answer {index + 1}", ceiling: ceiling)).ToList());

    public static RiskAnswerEntry Answer(string? text = "An answer", int? score = null, string? ceiling = null) =>
        new(text, score, ceiling);
}
