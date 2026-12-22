using MyWealthV2.Domain.RiskProfiles;

namespace MyWealthV2.Domain.Entities;

/// <summary>Risk-profiles R5, R9: one risk profile of a version, at its place from the least risk to the most.</summary>
public class RiskQuestionnaireProfile : BaseEntity
{
    private RiskQuestionnaireProfile()
    {
    }

    public int TenantId { get; private set; }

    public int VersionId { get; private set; }

    /// <summary>0 for the profile with the least risk.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    /// <summary>The lowest sum of scores that gives this profile, or none when no sum gives it.</summary>
    public int? ScoreFrom { get; private set; }

    internal static RiskQuestionnaireProfile Create(int tenantId, int position, RiskProfileEntry entry) => new()
    {
        TenantId = tenantId,
        Position = position,
        Name = RiskQuestionnaireContent.Normalise(entry.Name)!,
        Description = RiskQuestionnaireContent.Normalise(entry.Description),
        ScoreFrom = entry.ScoreFrom
    };
}
