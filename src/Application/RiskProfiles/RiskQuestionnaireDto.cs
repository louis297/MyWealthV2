using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R14: one version of the risk questionnaire of a Tenant. <paramref name="Starting"/> says that it is
/// the platform's example (R37).</summary>
public sealed record RiskQuestionnaireDto(
    int Version,
    bool Starting,
    string Name,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<RiskProfileDto> Profiles,
    IReadOnlyList<RiskQuestionDto> Questions,
    int LowestScore,
    int HighestScore)
{
    internal static RiskQuestionnaireDto From(RiskQuestionnaireVersion version) => new(
        version.Number,
        version.IsStarting,
        version.Name,
        version.IsStarting ? null : version.Created,
        version.ProfilesInOrder()
            .Select(profile => new RiskProfileDto(profile.Name, profile.Description, profile.ScoreFrom))
            .ToList(),
        version.QuestionsInOrder()
            .Select(question => new RiskQuestionDto(
                question.Number,
                question.Kind.ToString(),
                question.Text,
                question.AnswersInOrder()
                    .Select(answer => new RiskAnswerDto(answer.Number, answer.Text, answer.Score, answer.Ceiling?.Name))
                    .ToList()))
            .ToList(),
        version.LowestScore(),
        version.HighestScore());
}

/// <summary>Risk-profiles R9: a risk profile with the lowest sum that gives it, or none.</summary>
public sealed record RiskProfileDto(string Name, string? Description, int? ScoreFrom);

/// <summary>Risk-profiles R10.</summary>
public sealed record RiskQuestionDto(int Number, string Kind, string Text, IReadOnlyList<RiskAnswerDto> Answers);

/// <summary>Risk-profiles R10: the score of a tolerance answer, or the ceiling of a capacity answer when it has one.</summary>
public sealed record RiskAnswerDto(int Number, string Text, int? Score, string? Ceiling);
