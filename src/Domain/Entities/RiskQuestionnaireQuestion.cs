using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

/// <summary>Risk-profiles R10: one question of a version, with the answers a Customer can give.</summary>
public class RiskQuestionnaireQuestion : BaseEntity
{
    private readonly List<RiskQuestionnaireAnswer> _answers = [];

    private RiskQuestionnaireQuestion()
    {
    }

    public int TenantId { get; private set; }

    public int VersionId { get; private set; }

    /// <summary>From 1, in the order the questions were sent.</summary>
    public int Number { get; private set; }

    public RiskQuestionKind Kind { get; private set; }

    public string Text { get; private set; } = null!;

    /// <summary>The stored rows, in no order; a read takes <see cref="AnswersInOrder"/>.</summary>
    public IReadOnlyList<RiskQuestionnaireAnswer> Answers => _answers;

    public IReadOnlyList<RiskQuestionnaireAnswer> AnswersInOrder() => _answers.OrderBy(answer => answer.Number).ToList();

    internal static RiskQuestionnaireQuestion Create(
        int tenantId, int number, RiskQuestionEntry entry, Func<string?, RiskQuestionnaireProfile?> profileNamed)
    {
        var question = new RiskQuestionnaireQuestion
        {
            TenantId = tenantId,
            Number = number,
            Kind = entry.Kind!.Value,
            Text = RiskQuestionnaireContent.Normalise(entry.Text)!
        };
        question._answers.AddRange(entry.Answers.Select((answer, index) =>
            RiskQuestionnaireAnswer.Create(tenantId, index + 1, answer, profileNamed(answer.Ceiling))));
        return question;
    }
}
