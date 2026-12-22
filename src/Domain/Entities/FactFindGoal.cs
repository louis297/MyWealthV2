namespace MyWealthV2.Domain.Entities;

/// <summary>Fact-finds R17: a goal of a Customer as a thing that stays while the fact find changes. What it is, its name, its
/// amount, its day and how much it matters, is said by each version (<see cref="FactFindGoalStatement"/>).</summary>
public class FactFindGoal : BaseAuditableEntity
{
    private FactFindGoal()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int FactFindId { get; private set; }

    internal static FactFindGoal Create(int tenantId) => new() { TenantId = tenantId, PublicId = Guid.NewGuid() };
}
