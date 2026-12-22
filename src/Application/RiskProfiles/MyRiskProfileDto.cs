namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R31: the Customer's own risk profile, the staff item without the withdrawn assessments and without
/// the number of the current questionnaire.</summary>
public sealed record MyRiskProfileDto(
    MyRiskProfileAssessmentDto? Current, IReadOnlyList<RiskProfileAssessmentLineDto> Assessments);

/// <summary>Risk-profiles R31: one assessment for the Customer, the staff item without who recorded it.
/// <paramref name="Withdrawn"/> is always null: a withdrawn assessment is not returned.</summary>
public sealed record MyRiskProfileAssessmentDto(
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
    DateTimeOffset RecordedAt,
    RiskProfileWithdrawalDto? Withdrawn)
{
    internal static MyRiskProfileAssessmentDto From(RiskProfileAssessmentDto item) => new(
        item.Id, item.StatedOn, item.QuestionnaireVersion, item.QuestionnaireName, item.Answers, item.Score, item.ScoreProfile,
        item.Ceiling, item.CeilingFrom, item.WorkedOutProfile, item.Profile, item.ProfileDescription, item.Reason, item.Note,
        item.Departure, item.AboveCeiling, item.ProfileOnList, item.Current, item.RecordedAt, Withdrawn: null);
}
