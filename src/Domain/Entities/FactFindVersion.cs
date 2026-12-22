using MyWealthV2.Domain.FactFinds;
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

    /// <summary>Advice-records R28: when given advice first rested on this version, or null. A kept version is never changed
    /// again.</summary>
    public DateTimeOffset? KeptAt { get; private set; }

    /// <summary>The stored rows, in no order; a read takes <see cref="LinesInOrder"/>.</summary>
    public IReadOnlyList<FactFindLine> Lines => _lines;

    /// <summary>The stored rows, in no order; a read takes <see cref="GoalsInOrder"/>.</summary>
    public IReadOnlyList<FactFindGoalStatement> Goals => _goals;

    /// <summary>R11: what the Customer says they can put aside in a year, or null.</summary>
    public Money? SavingsPerYear => SavingsPerYearAmount is { } amount && SavingsPerYearCurrency is { } currency
        ? Money.Create(amount, currency)
        : null;

    internal static FactFindVersion Create(int tenantId, int number, int updatedByUserId, DateTimeOffset updatedAt) =>
        new() { TenantId = tenantId, Number = number, UpdatedByUserId = updatedByUserId, UpdatedAt = updatedAt };

    internal void Keep(DateTimeOffset keptAt) => KeptAt ??= keptAt;

    /// <summary>R25: replaces the four parts with <paramref name="content"/>, once it was found to be storable.
    /// <paramref name="goalOf"/> gives the goal an entry names, or a new one.</summary>
    internal void Replace(
        FactFindContent content, Func<FactFindGoalEntry, FactFindGoal> goalOf, int updatedByUserId, DateTimeOffset updatedAt)
    {
        var savings = content.Situation?.SavingsPerYear is { } sent ? Money.Create(sent.Amount!.Value, sent.Currency!) : null;
        SituationStatedOn = content.Situation?.StatedOn;
        SavingsPerYearAmount = savings?.Amount;
        SavingsPerYearCurrency = savings?.Currency;
        SituationNote = FactFindContent.Normalise(content.Situation?.Note);
        ReplaceLines(content.Situation?.Lines ?? []);
        NeedsStatedOn = content.Needs?.StatedOn;
        Needs = FactFindContent.Normalise(content.Needs?.Text);
        ExperienceStatedOn = content.Experience?.StatedOn;
        Experience = FactFindContent.Normalise(content.Experience?.Text);
        GoalsStatedOn = content.Goals?.StatedOn;
        ReplaceGoals(content.Goals?.Items ?? [], goalOf);
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = updatedAt;
    }

    /// <summary>A line has no id, so the row at each position takes the line sent there; what is left over goes.</summary>
    private void ReplaceLines(IReadOnlyList<FactFindLineEntry> entries)
    {
        for (var position = 0; position < entries.Count; position++)
        {
            var line = _lines.SingleOrDefault(row => row.Position == position);
            if (line is null)
            {
                line = FactFindLine.Create(TenantId, position);
                _lines.Add(line);
            }

            line.Set(entries[position]);
        }

        _lines.RemoveAll(line => line.Position >= entries.Count);
    }

    /// <summary>A goal keeps its row, so a new order moves rows. The position is unique in a version and a save updates one row
    /// at a time: the new positions are therefore a run that no stored row has, from 0 when that is free and after the last
    /// one when it is not.</summary>
    private void ReplaceGoals(
        IReadOnlyList<FactFindGoalEntry> entries, Func<FactFindGoalEntry, FactFindGoal> goalOf)
    {
        var start = _goals.Count == 0 || _goals.Min(row => row.Position) >= entries.Count
            ? 0
            : _goals.Max(row => row.Position) + 1;
        var kept = new List<FactFindGoalStatement>(entries.Count);
        for (var index = 0; index < entries.Count; index++)
        {
            var goal = goalOf(entries[index]);
            var statement = _goals.SingleOrDefault(row => row.Goal == goal);
            if (statement is null)
            {
                statement = FactFindGoalStatement.Create(TenantId, goal);
                _goals.Add(statement);
            }

            statement.Set(entries[index], start + index);
            kept.Add(statement);
        }

        _goals.RemoveAll(statement => !kept.Contains(statement));
    }

    /// <summary>R9: the lines in the order they were sent.</summary>
    public IReadOnlyList<FactFindLine> LinesInOrder() => _lines.OrderBy(line => line.Position).ToList();

    /// <summary>R16: the goals in the order they were sent.</summary>
    public IReadOnlyList<FactFindGoalStatement> GoalsInOrder() => _goals.OrderBy(goal => goal.Position).ToList();

    /// <summary>R19: the parts that hold nothing, in the order of <see cref="FactFindPart"/>. The investment experience is
    /// never among them. It says which parts hold something and nothing more (R20, R33).</summary>
    public IReadOnlyList<FactFindPart> Missing() =>
        FactFind.MissingWithoutFactFind.Where(part => part switch
        {
            FactFindPart.FinancialSituation => SituationStatedOn is null,
            FactFindPart.Needs => NeedsStatedOn is null,
            _ => GoalsStatedOn is null
        }).ToList();

    /// <summary>R21: the sums of the lines, one entry per currency, sorted by code. The savings per year are in no sum.</summary>
    public IReadOnlyList<FactFindTotal> Totals() =>
        _lines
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
}
