using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.UnitTests.RiskProfiles;

/// <summary>Small questionnaires for the tests, after the body of risk-profiles §8.1.</summary>
internal static class RiskQuestionnaires
{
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
