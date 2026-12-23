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
    public static ProjectionAssumptionsVersion Starting(int tenantId) => Create(
        tenantId,
        StartingNumber,
        ProjectionAssumptionsContent.Starting,
        ProjectionAssumptionsContent.Starting.Returns.Select(row => row.Profile!).ToList());

    /// <summary>R6, R7, R9: a version a person wrote, for the firm's current list of risk profiles. Content that cannot be stored
    /// throws a <see cref="DomainException"/>.</summary>
    public static ProjectionAssumptionsVersion Write(
        int tenantId, int number, ProjectionAssumptionsContent content, IReadOnlyCollection<string> currentProfiles)
    {
        if (number <= StartingNumber)
        {
            throw new DomainException("Version 1 is the starting assumptions; a written version has a higher number.");
        }

        return Create(tenantId, number, content, currentProfiles);
    }

    /// <summary>The returns in the order they were sent.</summary>
    public IReadOnlyList<ProjectionAssumptionReturn> ReturnsInOrder() => _returns.OrderBy(row => row.Position).ToList();

    /// <summary>R16: the return for the profile with <paramref name="name"/>, trimmed and without regard to case, or
    /// null.</summary>
    public ProjectionAssumptionReturn? ReturnFor(string? name) =>
        ProjectionAssumptionsContent.Normalise(name) is { } trimmed
            ? _returns.SingleOrDefault(row => string.Equals(row.ProfileName, trimmed, StringComparison.OrdinalIgnoreCase))
            : null;

    private static ProjectionAssumptionsVersion Create(
        int tenantId, int number, ProjectionAssumptionsContent content, IReadOnlyCollection<string> currentProfiles)
    {
        if (content.Refusals(currentProfiles).FirstOrDefault() is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        var version = new ProjectionAssumptionsVersion
        {
            TenantId = tenantId,
            Number = number,
            Basis = ProjectionAssumptionsContent.Normalise(content.Basis),
            InflationPercent = content.InflationPercent!.Value,
            ContributionGrowthPercent = content.ContributionGrowthPercent!.Value,
            SpendingReturnPercent = content.SpendingReturnPercent!.Value
        };
        version._returns.AddRange(content.Returns.Select((row, position) => ProjectionAssumptionReturn.Create(
            tenantId, position, NameOnList(currentProfiles, row.Profile), row.Percent!.Value)));
        return version;
    }

    /// <summary>R7: the name as the firm's list writes it.</summary>
    private static string NameOnList(IReadOnlyCollection<string> currentProfiles, string? sent) =>
        currentProfiles.First(name => string.Equals(
            name, ProjectionAssumptionsContent.Normalise(sent), StringComparison.OrdinalIgnoreCase));
}
