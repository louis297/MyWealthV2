using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

/// <summary>Risk-profiles R10: one answer a Customer can give. A tolerance answer has a score, a capacity answer has none and
/// may have a ceiling, a profile of its own version.</summary>
public class RiskQuestionnaireAnswer : BaseEntity
{
    private RiskQuestionnaireAnswer()
    {
    }

    public int TenantId { get; private set; }

    public int QuestionId { get; private set; }

    /// <summary>From 1, in the order the answers were sent.</summary>
    public int Number { get; private set; }

    public string Text { get; private set; } = null!;

    public int? Score { get; private set; }

    public int? CeilingProfileId { get; private set; }

    /// <summary>The highest profile this answer allows, or none.</summary>
    public RiskQuestionnaireProfile? Ceiling { get; private set; }

    internal static RiskQuestionnaireAnswer Create(
        int tenantId, int number, RiskAnswerEntry entry, RiskQuestionnaireProfile? ceiling) => new()
    {
        TenantId = tenantId,
        Number = number,
        Text = RiskQuestionnaireContent.Normalise(entry.Text)!,
        Score = entry.Score,
        Ceiling = ceiling
    };
}
