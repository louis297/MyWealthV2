using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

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
        var goals = goalIds.Count == 0
            ? []
            : await db.FactFinds.AsNoTracking()
                .Where(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId)
                .SelectMany(row => row.Versions.Where(version => !row.Versions.Any(later => later.Number > version.Number)))
                .SelectMany(version => version.Goals)
                .Where(statement => goalIds.Contains(statement.Goal.PublicId))
                .Select(statement => new { statement.Goal.PublicId, statement.GoalId })
                .ToDictionaryAsync(goal => goal.PublicId, goal => goal.GoalId, cancellationToken);
        AddIf(goals.Count < goalIds.Count, nameof(content.Recommendations), AdviceRecordContent.GoalsMessage);

        var replaced = content.Replaces is { } replaces
            ? await AdviceRecordReader.Of(db, customer).AsNoTracking()
                .Where(row => row.PublicId == replaces && row.Status == AdviceRecordStatus.Given)
                .Select(row => (int?)row.Id)
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        AddIf(content.Replaces is not null && replaced is null, nameof(content.Replaces), AdviceRecordContent.ReplacesMessage);

        return (new AdviceReferences(accounts, portfolios, goals, replaced), refusals);

        void AddIf(bool refused, string field, string message)
        {
            if (refused)
            {
                refusals.Add(new AdviceRefusal(field, message));
            }
        }
    }
}
