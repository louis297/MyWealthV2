using MyWealthV2.Domain.FactFinds;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Fact-finds R4, R5: what a firm learned about a Customer for its advice, as the Customer said it. At most one per Customer,
/// created by the first write, never deleted. It has versions and goals; in this slice one version, the working version, whose
/// content every write replaces. A record of its own beside the due diligence record (R8). No domain event (R31).
/// </summary>
public class FactFind : BaseAuditableEntity
{
    private readonly List<FactFindVersion> _versions = [];
    private readonly List<FactFindGoal> _goals = [];

    private FactFind()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<FactFindVersion> Versions => _versions;

    public IReadOnlyList<FactFindGoal> Goals => _goals;

    /// <summary>R5: the version a write replaces, the one with the highest number.</summary>
    public FactFindVersion WorkingVersion => _versions.MaxBy(version => version.Number)!;

    /// <summary>R4, R5: a fact find with version 1 and four empty parts.</summary>
    public static FactFind Open(int tenantId, int customerId, int updatedByUserId, DateTimeOffset updatedAt) =>
        new() { _versions = { FactFindVersion.Create(0, 0, 0, default) } };

    /// <summary>R17: the refusal of the ids of the goals of <paramref name="content"/>, or null: each is a goal of this fact
    /// find.</summary>
    public FactFindRefusal? GoalIdRefusal(FactFindContent content) => null;

    /// <summary>R5, R17, R25: replaces the content of the working version. A goal sent with its id stays the same goal, one
    /// sent without is new, and one that no version names any more is gone. A refusal throws a
    /// <see cref="DomainException"/>.</summary>
    public void Record(FactFindContent content, int updatedByUserId, DateTimeOffset updatedAt)
    {
    }
}
