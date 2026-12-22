using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R23, R24, R27: the item both reads return, from the working version.</summary>
internal static class FactFindReader
{
    /// <summary>The fact find of <paramref name="customer"/> with its versions, lines and goals, or null. Tracked, so that the
    /// second query completes the first: one query would return every line once per goal, with the texts on each row.</summary>
    public static async Task<FactFind?> StoredAsync(IApplicationDbContext db, User customer, CancellationToken cancellationToken)
    {
        var rows = db.FactFinds.Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId);
        var factFind = await rows
            .Include(row => row.Versions).ThenInclude(version => version.Goals).ThenInclude(statement => statement.Goal)
            .SingleOrDefaultAsync(cancellationToken);
        if (factFind is not null)
        {
            await rows.Include(row => row.Versions).ThenInclude(version => version.Lines).LoadAsync(cancellationToken);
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
                FactFindNetWorthDto.From(netWorth), null, null, null);
        }

        var version = factFind.WorkingVersion;
        var updatedBy = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => user.Id == version.UpdatedByUserId)
            .Select(user => new FactFindUpdatedByDto(user.PublicId, user.Name))
            .SingleOrDefaultAsync(cancellationToken);
        return new FactFindDto(
            version.Number,
            Situation(version),
            Text(version.NeedsStatedOn, version.Needs),
            Text(version.ExperienceStatedOn, version.Experience),
            Goals(version),
            Names(factFind.Missing()),
            factFind.Totals()
                .Select(total => new FactFindTotalDto(total.Currency, total.Income, total.Spending, total.Assets, total.Debts))
                .ToList(),
            FactFindNetWorthDto.From(netWorth),
            updatedBy,
            version.UpdatedAt,
            Convert.ToBase64String(factFind.RowVersion));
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
