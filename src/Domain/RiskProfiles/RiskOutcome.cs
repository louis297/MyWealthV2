namespace MyWealthV2.Domain.RiskProfiles;

/// <summary>Risk-profiles R21: the answer a Customer chose to one question, both by their number in the version.</summary>
public readonly record struct RiskAnswerChoice(int Question, int Answer);

/// <summary>
/// Risk-profiles R15 to R18: what a set of answers gives by the firm's own table. It is not a recommendation and says nothing
/// about what suits a Customer (R37).
/// </summary>
/// <param name="Score">The sum of the scores of the tolerance answers.</param>
/// <param name="ScoreProfile">The profile the version gives for that sum.</param>
/// <param name="Ceiling">The lowest ceiling among the capacity answers, or null.</param>
/// <param name="CeilingFrom">The numbers of the questions whose answer has that ceiling, rising.</param>
/// <param name="WorkedOutProfile">The lower of the two.</param>
public sealed record RiskOutcome(
    int Score,
    RiskQuestionnaireProfile ScoreProfile,
    RiskQuestionnaireProfile? Ceiling,
    IReadOnlyList<int> CeilingFrom,
    RiskQuestionnaireProfile WorkedOutProfile);
