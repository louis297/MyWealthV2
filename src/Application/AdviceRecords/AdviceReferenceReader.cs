using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R11, R13, R16: looks up what the ids of a document name, and refuses each id that is not what it has
/// to be. Every reason is refused in one way, so a message does not say that an id exists elsewhere.</summary>
internal static class AdviceReferenceReader
{
    public static async Task<(AdviceReferences References, IReadOnlyList<AdviceRefusal> Refusals)> ReadAsync(
        IApplicationDbContext db, User customer, AdviceRecordContent content, CancellationToken cancellationToken)
    {
        var refusals = new List<AdviceRefusal>();

        var accountIds = content.Recommendations.Select(entry => entry.AccountId).OfType<Guid>().ToList();
        var accounts = accountIds.Count == 0
            ? []
            : await db.Accounts.AsNoTracking()
                .Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId
                              && row.CustodyMode == CustodyMode.Custodial && row.Status == AccountStatus.Open
                              && accountIds.Contains(row.PublicId))
                .ToDictionaryAsync(row => row.PublicId, row => row.Id, cancellationToken);
        AddIf(accountIds.Exists(id => !accounts.ContainsKey(id)), nameof(content.Recommendations), AdviceRecordContent.AccountMessage);

        var portfolioIds = content.Recommendations.Select(entry => entry.PortfolioId).OfType<Guid>().Distinct().ToList();
        var portfolios = portfolioIds.Count == 0
            ? []
            : await db.Portfolios.AsNoTracking()
                .Where(row => row.TenantId == customer.TenantId && portfolioIds.Contains(row.PublicId))
                .ToDictionaryAsync(row => row.PublicId, row => row.Id, cancellationToken);
        AddIf(portfolios.Count < portfolioIds.Count, nameof(content.Recommendations), AdviceRecordContent.PortfolioMessage);

        var goalIds = content.Recommendations.SelectMany(entry => entry.GoalIds).Distinct().ToList();
        var goals = await FactFindReader.WorkingGoalIdsAsync(db, customer, goalIds, cancellationToken);
        AddIf(goals.Count < goalIds.Count, nameof(content.Recommendations), AdviceRecordContent.GoalsMessage);

        var replaced = content.Replaces is { } replaces
            ? await AdviceRecordReader.Of(db, customer).AsNoTracking()
                .Where(row => row.PublicId == replaces && row.Status == AdviceRecordStatus.Given)
                .Select(row => (int?)row.Id)
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        AddIf(content.Replaces is not null && replaced is null, nameof(content.Replaces), AdviceRecordContent.ReplacesMessage);

        // Goal-projections R28: every refusal of a projection is at one key.
        GoalProjectionReferences? projections = null;
        if (content.Projections.Count > 0)
        {
            (projections, var refused) = await GoalProjectionReferenceReader.ReadAsync(
                db, customer, content.Projections, cancellationToken);
            refusals.AddRange(refused.Select(refusal => new AdviceRefusal(nameof(content.Projections), refusal.Message)));
        }

        return (new AdviceReferences(accounts, portfolios, goals, replaced, projections), refusals);

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new AdviceRefusal(field, message));
            }
        }
    }
}
