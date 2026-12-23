using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R13, R19 to R24, R29: works projections out as things are at this moment: the goals of the fact find, the
/// valuation of each account for the current UTC day, and the version of the assumptions that it is handed. Stores nothing.
/// </summary>
public sealed class GoalProjectionReader(IApplicationDbContext db, IValueAccount valueAccount, TimeProvider time)
{
    /// <summary>R26: the item of the preview.</summary>
    internal async Task<GoalProjectionDto> PreviewAsync(
        User customer, GoalProjectionInputs inputs, GoalProjectionReferences references, CancellationToken cancellationToken)
    {
        var named = new NamedProjection(
            inputs, references.Goals[inputs.GoalId!.Value], inputs.AccountIds.Select(id => references.Accounts[id]).ToList());
        var projections = await WorkOutAsync(
            customer.TenantId!.Value, customer.Id, [named], references.Assumptions, cancellationToken);
        return projections.Single().Item();
    }

    /// <summary>R29: the items of a record in preparation, in its order.</summary>
    internal async Task<IReadOnlyList<GoalProjectionDto>> NowAsync(AdviceRecord record, CancellationToken cancellationToken)
    {
        if (record.Projections.Count == 0)
        {
            return [];
        }

        var assumptions = await CurrentProjectionAssumptions.ReadAsync(db, record.TenantId, cancellationToken);
        return (await WorkOutAsync(record, assumptions, cancellationToken)).Select(projection => projection.Item()).ToList();
    }

    /// <summary>R30: the projections of a record that is to be given, by the internal id of the goal. The caller holds the lock on
    /// the Tenant and saves: a Tenant that has written no assumptions gets version 1 as a row, which the record will name
    /// (R5).</summary>
    internal async Task<IReadOnlyDictionary<int, AdviceProjectionBasis>> ForGiveAsync(
        AdviceRecord record, CancellationToken cancellationToken)
    {
        if (record.Projections.Count == 0)
        {
            return new Dictionary<int, AdviceProjectionBasis>();
        }

        var assumptions = await CurrentProjectionAssumptions.ForWriteAsync(db, record.TenantId, cancellationToken);
        return (await WorkOutAsync(record, assumptions, cancellationToken)).ToDictionary(
            projection => projection.Named.GoalId,
            projection => new AdviceProjectionBasis(
                projection.Outcome,
                projection.Named.AccountIds.Zip(projection.Accounts).ToDictionary(pair => pair.First, pair => pair.Second.Projected)));
    }

    private Task<IReadOnlyList<WorkedOut>> WorkOutAsync(
        AdviceRecord record, ProjectionAssumptionsVersion assumptions, CancellationToken cancellationToken) =>
        WorkOutAsync(
            record.TenantId,
            record.CustomerId,
            record.ProjectionsInOrder()
                .Select(row => new NamedProjection(row, row.GoalId, row.Accounts.Select(account => account.AccountId).ToList()))
                .ToList(),
            assumptions,
            cancellationToken);

    /// <summary>What a projection names, with the internal ids.</summary>
    private sealed record NamedProjection(IGoalProjectionTerms Terms, int GoalId, IReadOnlyList<int> AccountIds);

    /// <summary>A goal with what the latest version that names it says, and whether that is the working version.</summary>
    private sealed record GoalRead(GoalProjectionGoalDto Item, bool IsNamed)
    {
        public ProjectedGoal? Projected => IsNamed ? new ProjectedGoal(Item.Amount?.Amount, Item.Amount?.Currency, Item.TargetDate) : null;
    }

    private sealed record AccountRead(GoalProjectionAccountDto Item, ProjectedAccount Projected);

    /// <summary>A projection with what it was worked out from.</summary>
    private sealed record WorkedOut(
        NamedProjection Named, GoalRead Goal, IReadOnlyList<AccountRead> Accounts, string ReturnProfile, GoalProjectionOutcome Outcome)
    {
        public GoalProjectionDto Item() => new(
            Goal.Item,
            Named.Terms.Currency!,
            GoalProjectionAccountDto.InOrder(Accounts.Select(account => account.Item)),
            Named.Terms.OtherAmount,
            Named.Terms.ContributionPerYear,
            ReturnProfile,
            Named.Terms.SpendingYears,
            Outcome.Missing.Select(gap => gap.ToString()).ToList(),
            Outcome.Result is { } result ? GoalProjectionResultDto.From(result) : null);
    }

    private async Task<IReadOnlyList<WorkedOut>> WorkOutAsync(
        int tenantId,
        int customerId,
        IReadOnlyList<NamedProjection> projections,
        ProjectionAssumptionsVersion assumptions,
        CancellationToken cancellationToken)
    {
        // R19: the day of the figures and of every valuation.
        var asOf = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var goals = await GoalsAsync(
            tenantId, customerId, projections.Select(projection => projection.GoalId).ToList(), cancellationToken);
        var accounts = await AccountsAsync(
            tenantId, projections.SelectMany(projection => projection.AccountIds).ToList(), asOf, cancellationToken);
        return projections.Select(WorkOut).ToList();

        WorkedOut WorkOut(NamedProjection named)
        {
            var goal = goals[named.GoalId];
            var counted = named.AccountIds.Select(id => accounts[id]).ToList();
            var profile = named.Terms.ReturnProfile!;
            return new WorkedOut(
                named,
                goal,
                counted,
                assumptions.ReturnFor(profile)?.ProfileName ?? profile,
                GoalProjection.WorkOut(
                    named.Terms, goal.Projected, counted.Select(account => account.Projected).ToList(), assumptions, asOf));
        }
    }

    /// <summary>R11, R29: the goals by internal id, each as the latest version of the fact find that names it says it.</summary>
    private async Task<Dictionary<int, GoalRead>> GoalsAsync(
        int tenantId, int customerId, IReadOnlyList<int> goalIds, CancellationToken cancellationToken)
    {
        var factFinds = db.FactFinds.AsNoTracking().Where(row => row.CustomerId == customerId && row.TenantId == tenantId);
        var versions = await factFinds.SelectMany(row => row.Versions)
            .Include(version => version.Goals)
            .OrderByDescending(version => version.Number)
            .ToListAsync(cancellationToken);
        return (await factFinds.SelectMany(row => row.Goals)
                .Where(goal => goalIds.Contains(goal.Id))
                .Select(goal => new { goal.Id, goal.PublicId })
                .ToListAsync(cancellationToken))
            .ToDictionary(goal => goal.Id, goal =>
            {
                var version = versions.Find(row => row.Goals.Any(statement => statement.GoalId == goal.Id));
                var statement = version?.Goals.Single(row => row.GoalId == goal.Id);
                return new GoalRead(
                    GoalProjectionGoalDto.From(goal.PublicId, statement), version is not null && version == versions[0]);
            });
    }

    /// <summary>R13: the accounts by internal id, each with <c>total</c> of its valuation for <paramref name="day"/> as
    /// <c>GET /accounts/{id}/valuation</c> gives it.</summary>
    private async Task<Dictionary<int, AccountRead>> AccountsAsync(
        int tenantId, IReadOnlyList<int> accountIds, DateOnly day, CancellationToken cancellationToken)
    {
        var accounts = new Dictionary<int, AccountRead>();
        if (accountIds.Count == 0)
        {
            return accounts;
        }

        foreach (var account in await db.Accounts.AsNoTracking()
                     .Where(row => row.TenantId == tenantId && accountIds.Contains(row.Id))
                     .ToListAsync(cancellationToken))
        {
            var valuation = (await valueAccount.ForDayAsync(account, day, cancellationToken)).Valuation;
            accounts[account.Id] = new AccountRead(
                new GoalProjectionAccountDto(account.PublicId, account.Name, valuation.Total, valuation.Complete),
                new ProjectedAccount(account.Status == AccountStatus.Open, valuation.Total, valuation.Complete));
        }

        return accounts;
    }
}
