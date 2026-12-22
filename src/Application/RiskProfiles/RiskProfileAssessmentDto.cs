using MyWealthV2.Application.Common.Models;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R29: the risk profile of a Customer for the firm. <paramref name="Current"/> is null while no
/// assessment is in force.</summary>
public sealed record CustomerRiskProfileDto(
    RiskProfileAssessmentDto? Current, IReadOnlyList<RiskProfileAssessmentLineDto> Assessments, int CurrentQuestionnaireVersion);

/// <summary>Risk-profiles R29: one line for each assessment.</summary>
public sealed record RiskProfileAssessmentLineDto(
    Guid Id,
    DateOnly StatedOn,
    int QuestionnaireVersion,
    string Profile,
    string Departure,
    DateTimeOffset RecordedAt,
    bool Withdrawn,
    bool Current);

/// <summary>Risk-profiles R30: one assessment for the firm.</summary>
public sealed record RiskProfileAssessmentDto(
    Guid Id,
    DateOnly StatedOn,
    int QuestionnaireVersion,
    string QuestionnaireName,
    IReadOnlyList<RiskProfileAssessmentAnswerDto> Answers,
    int Score,
    string ScoreProfile,
    string? Ceiling,
    IReadOnlyList<int> CeilingFrom,
    string WorkedOutProfile,
    string Profile,
    string? ProfileDescription,
    string? Reason,
    string? Note,
    string Departure,
    bool AboveCeiling,
    bool ProfileOnList,
    bool Current,
    PersonRefDto? RecordedBy,
    DateTimeOffset RecordedAt,
    RiskProfileWithdrawalDto? Withdrawn);

/// <summary>Risk-profiles R30: a question of the version with the answer that was chosen.</summary>
public sealed record RiskProfileAssessmentAnswerDto(
    int Question, string Kind, string Text, int Answer, string AnswerText, int? Score, string? Ceiling);

/// <summary>Risk-profiles R26: who withdrew an assessment, when and why.</summary>
public sealed record RiskProfileWithdrawalDto(PersonRefDto? By, DateTimeOffset At, string Note);
