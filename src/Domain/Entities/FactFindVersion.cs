using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Fact-finds R5, R6: one whole set of the four parts of a fact find, numbered from 1. A part with no stated day was not asked
/// yet and holds nothing. It keeps who last wrote it and when (R32), and not what a write replaced.
/// </summary>
public class FactFindVersion : BaseAuditableEntity
{
    private readonly List<FactFindLine> _lines = [];
    private readonly List<FactFindGoalStatement> _goals = [];

    private FactFindVersion()
    {
    }

    public int TenantId { get; private set; }

    public int FactFindId { get; private set; }

    public int Number { get; private set; }

    public DateOnly? SituationStatedOn { get; private set; }

    public decimal? SavingsPerYearAmount { get; private set; }

    public string? SavingsPerYearCurrency { get; private set; }

    public string? SituationNote { get; private set; }

    public DateOnly? NeedsStatedOn { get; private set; }

    public string? Needs { get; private set; }

    public DateOnly? ExperienceStatedOn { get; private set; }

    public string? Experience { get; private set; }

    public DateOnly? GoalsStatedOn { get; private set; }

    public int UpdatedByUserId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The stored rows, in no order; a read takes <see cref="LinesInOrder"/>.</summary>
    public IReadOnlyList<FactFindLine> Lines => _lines;

    /// <summary>The stored rows, in no order; a read takes <see cref="GoalsInOrder"/>.</summary>
    public IReadOnlyList<FactFindGoalStatement> Goals => _goals;

    /// <summary>R11: what the Customer says they can put aside in a year, or null.</summary>
    public Money? SavingsPerYear => SavingsPerYearAmount is { } amount && SavingsPerYearCurrency is { } currency
        ? Money.Create(amount, currency)
        : null;

    internal static FactFindVersion Create(int tenantId, int number, int updatedByUserId, DateTimeOffset updatedAt) => new();

    /// <summary>R9: the lines in the order they were sent.</summary>
    public IReadOnlyList<FactFindLine> LinesInOrder() => _lines.OrderBy(line => line.Position).ToList();

    /// <summary>R16: the goals in the order they were sent.</summary>
    public IReadOnlyList<FactFindGoalStatement> GoalsInOrder() => _goals.OrderBy(goal => goal.Position).ToList();
}
