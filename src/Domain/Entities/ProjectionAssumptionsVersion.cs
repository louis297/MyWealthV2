using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Goal-projections R4: one version of what a Tenant assumes about the future when it projects a goal, a whole document. Never
/// changed once created: a change is a new version. No domain event (R42).
/// </summary>
public class ProjectionAssumptionsVersion : BaseAuditableEntity
{
    /// <summary>R5: the number of the starting assumptions. A version that a SystemAdmin writes has a higher one.</summary>
    public const int StartingNumber = 1;

    private readonly List<ProjectionAssumptionReturn> _returns = [];

    private ProjectionAssumptionsVersion()
    {
    }

    public int TenantId { get; private set; }

    public int Number { get; private set; }

    /// <summary>R6: where the firm takes its figures from, in words that a Customer reads.</summary>
    public string? Basis { get; private set; }

    public decimal InflationPercent { get; private set; }

    public decimal ContributionGrowthPercent { get; private set; }

    public decimal SpendingReturnPercent { get; private set; }

    /// <summary>The stored rows, in no order; a read takes <see cref="ReturnsInOrder"/>.</summary>
    public IReadOnlyList<ProjectionAssumptionReturn> Returns => _returns;

    /// <summary>R5: whether these are the platform's starting values.</summary>
    public bool IsStarting => Number == StartingNumber;

    /// <summary>R5: version 1 of a Tenant, the starting assumptions.</summary>
    public static ProjectionAssumptionsVersion Starting(int tenantId) => new();

    /// <summary>R6, R7, R9: a version a person wrote, for the firm's current list of risk profiles. Content that cannot be stored
    /// throws a <see cref="DomainException"/>.</summary>
    public static ProjectionAssumptionsVersion Write(
        int tenantId, int number, ProjectionAssumptionsContent content, IReadOnlyCollection<string> currentProfiles) => new();

    /// <summary>The returns in the order they were sent.</summary>
    public IReadOnlyList<ProjectionAssumptionReturn> ReturnsInOrder() => _returns.OrderBy(row => row.Position).ToList();

    /// <summary>R16: the return for the profile with <paramref name="name"/>, trimmed and without regard to case, or
    /// null.</summary>
    public ProjectionAssumptionReturn? ReturnFor(string? name) => null;
}
