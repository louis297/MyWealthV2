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
    public static FactFind Open(int tenantId, int customerId, int updatedByUserId, DateTimeOffset updatedAt)
    {
        var factFind = new FactFind { TenantId = tenantId, CustomerId = customerId };
        factFind._versions.Add(FactFindVersion.Create(tenantId, 1, updatedByUserId, updatedAt));
        return factFind;
    }

    /// <summary>R17: the refusal of the ids of the goals of <paramref name="content"/>, or null: each is a goal of this fact
    /// find.</summary>
    public FactFindRefusal? GoalIdRefusal(FactFindContent content) =>
        content.Goals?.Items.Any(entry => entry.Id is { } id && _goals.All(goal => goal.PublicId != id)) == true
            ? new FactFindRefusal(nameof(FactFindContent.Goals), FactFindContent.GoalIdMessage)
            : null;

    /// <summary>R5, R17, R25: replaces the content of the working version. A goal sent with its id stays the same goal, one
    /// sent without is new, and one that no version names any more is gone. A refusal throws a
    /// <see cref="DomainException"/>.</summary>
    public void Record(FactFindContent content, int updatedByUserId, DateTimeOffset updatedAt)
    {
        if ((content.Refusals().FirstOrDefault() ?? GoalIdRefusal(content)) is { } refusal)
        {
            throw new DomainException(refusal.Message);
        }

        WorkingVersion.Replace(content, GoalOf, updatedByUserId, updatedAt);
        _goals.RemoveAll(goal => _versions.All(version => version.Goals.All(statement => statement.Goal != goal)));
    }

    /// <summary>R19 for a Customer with no fact find: all three.</summary>
    public static IReadOnlyList<FactFindPart> MissingWithoutFactFind { get; } =
        [FactFindPart.FinancialSituation, FactFindPart.Needs, FactFindPart.Goals];

    /// <summary>R19: the parts of the working version that hold nothing, in the order of <see cref="FactFindPart"/>. The
    /// investment experience is never among them. It says which parts hold something and nothing more (R20, R33).</summary>
    public IReadOnlyList<FactFindPart> Missing()
    {
        var version = WorkingVersion;
        return MissingWithoutFactFind.Where(part => part switch
        {
            FactFindPart.FinancialSituation => version.SituationStatedOn is null,
            FactFindPart.Needs => version.NeedsStatedOn is null,
            _ => version.GoalsStatedOn is null
        }).ToList();
    }

    /// <summary>R21: the sums of the lines of the working version, one entry per currency, sorted by code. The savings per year
    /// are in no sum.</summary>
    public IReadOnlyList<FactFindTotal> Totals() =>
        WorkingVersion.Lines
            .GroupBy(line => line.Amount.Currency)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new FactFindTotal(
                group.Key,
                SumOf(group, FactFindLineKind.Income),
                SumOf(group, FactFindLineKind.Spending),
                SumOf(group, FactFindLineKind.Asset),
                SumOf(group, FactFindLineKind.Debt)))
            .ToList();

    private static decimal SumOf(IEnumerable<FactFindLine> lines, FactFindLineKind kind) =>
        lines.Where(line => line.Kind == kind).Sum(line => line.AmountValue);

    private FactFindGoal GoalOf(FactFindGoalEntry entry)
    {
        if (entry.Id is { } id)
        {
            return _goals.Single(goal => goal.PublicId == id);
        }

        var goal = FactFindGoal.Create(TenantId);
        _goals.Add(goal);
        return goal;
    }
}
