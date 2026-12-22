namespace MyWealthV2.Domain.Entities;

/// <summary>Risk-profiles R25: the answer chosen to one question of the version of an assessment, keyed by the two.</summary>
public class RiskProfileAssessmentAnswer
{
    private RiskProfileAssessmentAnswer()
    {
    }

    public int AssessmentId { get; private set; }

    public int QuestionId { get; private set; }

    public int AnswerId { get; private set; }

    public int TenantId { get; private set; }

    public RiskQuestionnaireQuestion Question { get; private set; } = null!;

    public RiskQuestionnaireAnswer Answer { get; private set; } = null!;

    internal static RiskProfileAssessmentAnswer Create(
        int tenantId, RiskQuestionnaireQuestion question, RiskQuestionnaireAnswer answer) =>
        new() { TenantId = tenantId, Question = question, Answer = answer };
}
