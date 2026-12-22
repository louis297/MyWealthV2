extern alias BackOfficeHost;

using BackOfficeHost::MyWealthV2.BackOffice;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The risk questionnaires the Back Office tests read: the platform's starting one, and one a firm wrote.</summary>
internal static class RiskQuestionnaireDocuments
{
    public static readonly DateTimeOffset WrittenAt = new(2026, 12, 22, 2, 13, 0, TimeSpan.Zero);

    public static RiskQuestionnaireItem Starting() => Item(RiskQuestionnaireVersion.Starting(1), null);

    /// <summary>Version 3: one profile only a person sets, questions of both kinds in a mixed order, two ceilings.</summary>
    public static RiskQuestionnaireItem Written() => Item(RiskQuestionnaireVersion.Write(1, 3, WrittenContent()), WrittenAt);

    public static RiskQuestionnaireContent WrittenContent() => new(
        "Our own questions",
        [
            new RiskProfileEntry("Cash only", "For money that is needed soon.", null),
            new RiskProfileEntry("Steady", null, 0),
            new RiskProfileEntry("Middle", "Some falls in value.", 5),
            new RiskProfileEntry("Bold", "Large falls in value.", 11)
        ],
        [
            new RiskQuestionEntry(RiskQuestionKind.Capacity, "When is the money needed?",
                [new("Within a year", null, "Cash only"), new("Within five years", null, "Steady"), new("Later", null, null)]),
            new RiskQuestionEntry(RiskQuestionKind.Tolerance, "How do you feel about a fall?",
                [new("Bad", 0, null), new("Neither", 4, null), new("Fine", 9, null)]),
            new RiskQuestionEntry(RiskQuestionKind.Tolerance, "What did you do in the last one?",
                [new("Sold", 1, null), new("Kept", 6, null)]),
            new RiskQuestionEntry(RiskQuestionKind.Capacity, "Do you live on this money?",
                [new("Yes", null, "Steady"), new("In part", null, "Middle"), new("No", null, null)])
        ]);

    /// <summary>A version as <c>GET …/risk-questionnaire</c> gives it (risk-profiles R14).</summary>
    private static RiskQuestionnaireItem Item(RiskQuestionnaireVersion version, DateTimeOffset? createdAt) => new(
        version.Number,
        version.IsStarting,
        version.Name,
        createdAt,
        version.ProfilesInOrder().Select(profile => new RiskProfileItem(profile.Name, profile.Description, profile.ScoreFrom)).ToList(),
        version.QuestionsInOrder().Select(question => new RiskQuestionItem(
            question.Number,
            question.Kind.ToString(),
            question.Text,
            question.AnswersInOrder().Select(answer => new RiskAnswerItem(answer.Number, answer.Text, answer.Score, answer.Ceiling?.Name)).ToList())).ToList(),
        version.LowestScore(),
        version.HighestScore());
}
