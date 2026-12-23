using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections R11, R13, R16: looks up what projections name, and refuses each name that is not what it has to be.
/// Every reason is refused in one way, so a message does not say that an id exists elsewhere.</summary>
internal static class GoalProjectionReferenceReader
{
    public static async Task<(GoalProjectionReferences References, IReadOnlyList<GoalProjectionRefusal> Refusals)> ReadAsync(
        IApplicationDbContext db, User customer, IReadOnlyList<GoalProjectionInputs> projections, CancellationToken cancellationToken)
    {
        var tenantId = customer.TenantId!.Value;
        var goals = await FactFindReader.WorkingGoalIdsAsync(
            db, customer, projections.Select(inputs => inputs.GoalId).OfType<Guid>().Distinct().ToList(), cancellationToken);
        var accountIds = projections.SelectMany(inputs => inputs.AccountIds).Distinct().ToList();
        var accounts = accountIds.Count == 0
            ? []
            : await db.Accounts.AsNoTracking()
                .Where(row => row.CustomerId == customer.Id && row.TenantId == tenantId && row.Status == AccountStatus.Open
                              && accountIds.Contains(row.PublicId))
                .Select(row => new { row.PublicId, row.Id, row.Currency })
                .ToDictionaryAsync(row => row.PublicId, cancellationToken);
        var assumptions = await CurrentProjectionAssumptions.ReadAsync(db, tenantId, cancellationToken);

        var refusals = new List<GoalProjectionRefusal>();
        foreach (var inputs in projections)
        {
            AddIf(
                inputs.GoalId is not { } goal || !goals.ContainsKey(goal), nameof(inputs.GoalId), GoalProjectionInputs.GoalMessage);
            AddIf(
                inputs.AccountIds.Any(id => !accounts.TryGetValue(id, out var account)
                                            || !string.Equals(account.Currency, inputs.Currency, StringComparison.OrdinalIgnoreCase)),
                nameof(inputs.AccountIds),
                GoalProjectionInputs.AccountsMessage);
            AddIf(
                assumptions.ReturnFor(inputs.ReturnProfile) is null,
                nameof(inputs.ReturnProfile),
                GoalProjectionInputs.ReturnProfileMessage);
        }

        return (
            new GoalProjectionReferences(goals, accounts.ToDictionary(entry => entry.Key, entry => entry.Value.Id), assumptions),
            refusals.Distinct().ToList());

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new GoalProjectionRefusal(field, message));
            }
        }
    }
}
