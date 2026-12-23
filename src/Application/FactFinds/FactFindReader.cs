using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R23, R24, R27: the item both reads return, from the working version, and
/// advice-records R41: one version by its number.</summary>
internal static class FactFindReader
{
    /// <summary>The fact find of <paramref name="customer"/> with its versions, lines and goals, or null. Tracked, so that the
    /// later queries complete the first: one query would return every line once per goal, with the texts on each row.</summary>
    public static async Task<FactFind?> StoredAsync(IApplicationDbContext db, User customer, CancellationToken cancellationToken)
    {
        var rows = db.FactFinds.Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId);
        var factFind = await rows
            .Include(row => row.Versions).ThenInclude(version => version.Goals).ThenInclude(statement => statement.Goal)
            .SingleOrDefaultAsync(cancellationToken);
        if (factFind is not null)
        {
            await rows.Include(row => row.Versions).ThenInclude(version => version.Lines).LoadAsync(cancellationToken);

            // A goal that no version names any more is loaded too, while advice in preparation still names it.
            await rows.Include(row => row.Goals).LoadAsync(cancellationToken);
        }

        return factFind;
    }

    /// <summary>The item with <paramref name="netWorth"/>, what the net worth read says of the Customer now (R22).</summary>
    public static async Task<FactFindDto> ReadAsync(
        IApplicationDbContext db, User customer, NetWorthDto netWorth, CancellationToken cancellationToken)
    {
        if (await StoredAsync(db, customer, cancellationToken) is not { } factFind)
        {
            return new FactFindDto(
                null, null, null, null, null, Names(FactFind.MissingWithoutFactFind), [],
                FactFindNetWorthDto.From(netWorth), null, null, null, false, []);
        }

        var item = await ItemAsync(db, factFind, factFind.WorkingVersion, cancellationToken);
        return new FactFindDto(
            item.Version, item.Situation, item.Needs, item.Experience, item.Goals, item.Missing, item.Totals,
            FactFindNetWorthDto.From(netWorth), item.UpdatedBy, item.UpdatedAt,
            Convert.ToBase64String(factFind.RowVersion), item.Kept, item.Versions);
    }

    /// <summary>Advice-records R41: the version <paramref name="number"/> of the fact find of <paramref name="customer"/>; a
    /// number that is not one of its versions → 404.</summary>
    public static async Task<FactFindVersionDto> ReadVersionAsync(
        IApplicationDbContext db, User customer, int number, CancellationToken cancellationToken)
    {
        var factFind = await StoredAsync(db, customer, cancellationToken);
        return factFind?.Versions.SingleOrDefault(version => version.Number == number) is { } version
            ? await ItemAsync(db, factFind, version, cancellationToken)
            : throw new NotFoundException("Fact find version", number);
    }

    /// <summary>Advice-records R13, goal-projections R11: the internal ids of those of <paramref name="goalIds"/> that the working
    /// version of the fact find of <paramref name="customer"/> names.</summary>
    public static async Task<Dictionary<Guid, int>> WorkingGoalIdsAsync(
        IApplicationDbContext db, User customer, IReadOnlyCollection<Guid> goalIds, CancellationToken cancellationToken) =>
        goalIds.Count == 0
            ? []
            : await db.FactFinds.AsNoTracking()
                .Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId)
                .SelectMany(row => row.Versions.Where(version => !row.Versions.Any(later => later.Number > version.Number)))
                .SelectMany(version => version.Goals)
                .Where(statement => goalIds.Contains(statement.Goal.PublicId))
                .Select(statement => new { statement.Goal.PublicId, statement.GoalId })
                .ToDictionaryAsync(goal => goal.PublicId, goal => goal.GoalId, cancellationToken);

    private static async Task<FactFindVersionDto> ItemAsync(
        IApplicationDbContext db, FactFind factFind, FactFindVersion version, CancellationToken cancellationToken)
    {
        var updatedBy = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => user.Id == version.UpdatedByUserId)
            .Select(user => new FactFindUpdatedByDto(user.PublicId, user.Name))
            .SingleOrDefaultAsync(cancellationToken);
        return new FactFindVersionDto(
            version.Number,
            Situation(version),
            Text(version.NeedsStatedOn, version.Needs),
            Text(version.ExperienceStatedOn, version.Experience),
            Goals(version),
            Names(version.Missing()),
            version.Totals()
                .Select(total => new FactFindTotalDto(total.Currency, total.Income, total.Spending, total.Assets, total.Debts))
                .ToList(),
            updatedBy,
            version.UpdatedAt,
            version.KeptAt is not null,
            factFind.Versions
                .OrderByDescending(row => row.Number)
                .Select(row => new FactFindVersionLineDto(row.Number, row.KeptAt))
                .ToList());
    }

    private static List<string> Names<T>(IEnumerable<T> values) where T : struct, Enum =>
        values.Select(value => value.ToString()).ToList();

    private static FactFindSituationDto? Situation(FactFindVersion version) =>
        version.SituationStatedOn is not { } statedOn
            ? null
            : new FactFindSituationDto(
                statedOn,
                version.LinesInOrder()
                    .Select(line => new FactFindLineDto(
                        line.Kind.ToString(), line.Name, line.Amount.Amount, line.Amount.Currency))
                    .ToList(),
                Amount(version.SavingsPerYear),
                version.SituationNote);

    private static FactFindTextDto? Text(DateOnly? statedOn, string? text) =>
        statedOn is { } day && text is not null ? new FactFindTextDto(day, text) : null;

    private static FactFindGoalsDto? Goals(FactFindVersion version) =>
        version.GoalsStatedOn is not { } statedOn
            ? null
            : new FactFindGoalsDto(
                statedOn,
                version.GoalsInOrder()
                    .Select(goal => new FactFindGoalDto(
                        goal.Goal.PublicId, goal.Name, Amount(goal.Amount), goal.TargetDate, goal.Importance.ToString()))
                    .ToList());

    private static FactFindAmountDto? Amount(Money? money) => money is null ? null : new FactFindAmountDto(money.Amount, money.Currency);
}
