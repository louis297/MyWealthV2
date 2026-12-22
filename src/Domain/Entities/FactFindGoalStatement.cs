using MyWealthV2.Domain.FactFinds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>Fact-finds R16, R18: what a version says of a goal, keyed by the two. The amount is in the money of the stated day
/// of the goals.</summary>
public class FactFindGoalStatement
{
    private FactFindGoalStatement()
    {
    }

    public int VersionId { get; private set; }

    public int GoalId { get; private set; }

    public int TenantId { get; private set; }

    public FactFindGoal Goal { get; private set; } = null!;

    /// <summary>Orders the goals as they were sent; the number itself means nothing.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = null!;

    public decimal? AmountValue { get; private set; }

    public string? Currency { get; private set; }

    public DateOnly? TargetDate { get; private set; }

    public GoalImportance Importance { get; private set; }

    public Money? Amount => AmountValue is { } amount && Currency is { } currency ? Money.Create(amount, currency) : null;

    internal static FactFindGoalStatement Create(int tenantId, FactFindGoal goal) => new() { TenantId = tenantId, Goal = goal };

    /// <summary>Takes what a goal of a write says, once it was found to be storable.</summary>
    internal void Set(FactFindGoalEntry entry, int position)
    {
        var amount = entry.Amount is { } sent ? Money.Create(sent.Amount!.Value, sent.Currency!) : null;
        Position = position;
        Name = FactFindContent.Normalise(entry.Name)!;
        AmountValue = amount?.Amount;
        Currency = amount?.Currency;
        TargetDate = entry.TargetDate;
        Importance = entry.Importance!.Value;
    }
}
