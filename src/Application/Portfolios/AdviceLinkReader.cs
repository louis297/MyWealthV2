using FluentValidation.Results;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Portfolios;

/// <summary>Advice-assignments R6, R7, R10: the recommendations that advice links name, with their records as they are now.</summary>
internal static class AdviceLinkReader
{
    public const string RecommendationMessage =
        "RecommendationId must be a recommendation of an advice record in force of the account's customer, for this account or for a new account.";

    /// <summary>R6: the record of the recommendation for a new account has a recommendation for the account.</summary>
    public const string OwnRecommendationMessage =
        "The advice record has a recommendation for this account. Name that one, not the one for a new account.";

    /// <summary>R7: another account holds the recommendation for a new account.</summary>
    public const string HeldMessage =
        "Another account of the customer names this recommendation for a new account. On that account, link other advice, say why it follows none, or take the portfolio off.";

    /// <summary>A recommendation that a line names, by its internal id, with its record.</summary>
    public sealed record Linked(
        int Id, RecommendationState State, LinkedRecommendationDto Recommendation, LinkedAdviceRecordDto Record);

    /// <summary>R6, R7: the recommendation a person may name for <paramref name="account"/>, else 400. What R6 refuses has one
    /// message for every reason, so that it tells nothing about a record the caller may not read. Two refusals of a
    /// recommendation for a new account come after those and have a message of their own, since the caller manages this
    /// account and so reads the record and the other accounts of its Customer: the record has a recommendation for this
    /// account, and another account holds the recommendation. The transaction of the caller holds the lock on the Tenant, so that two accounts
    /// do not take the same recommendation for a new account.</summary>
    public static async Task<Linked> NamedAsync(
        IApplicationDbContext db, Account account, Guid recommendationId, CancellationToken cancellationToken)
    {
        var named = await db.AdviceRecords
            .Where(record => record.TenantId == account.TenantId && record.CustomerId == account.CustomerId
                             && record.Status == AdviceRecordStatus.Given
                             && !db.AdviceRecords.Any(later =>
                                 later.ReplacesAdviceRecordId == record.Id && later.Status == AdviceRecordStatus.Given))
            .SelectMany(record => record.Recommendations)
            .Where(row => row.PublicId == recommendationId && (row.AccountId == account.Id || row.AccountId == null))
            .Select(row => new { row.Id, row.AccountId, row.AdviceRecordId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw Refused(RecommendationMessage);
        if (named.AccountId is null)
        {
            // R6: the record says what to do with this account in a recommendation of its own.
            var ofItsOwn = await db.AdviceRecords
                .Where(record => record.Id == named.AdviceRecordId)
                .SelectMany(record => record.Recommendations)
                .AnyAsync(row => row.AccountId == account.Id, cancellationToken);
            if (ofItsOwn)
            {
                throw Refused(OwnRecommendationMessage);
            }

            if (await IsHeldByAnotherAccountAsync(db, account, named.Id, cancellationToken))
            {
                throw Refused(HeldMessage);
            }
        }

        return (await ReadAsync(db, [named.Id], cancellationToken))[named.Id];
    }

    /// <summary>R7: whether the Active assignment of another account names the recommendation in its advice link, which is its
    /// last line. A removed assignment and an earlier line hold nothing.</summary>
    private static Task<bool> IsHeldByAnotherAccountAsync(
        IApplicationDbContext db, Account account, int recommendationId, CancellationToken cancellationToken) =>
        db.AccountPortfolioAssignments.AnyAsync(
            assignment => assignment.AccountId != account.Id
                          && assignment.Status == AssignmentStatus.Active
                          && assignment.AdviceLines
                              .OrderByDescending(line => line.LinkedAt)
                              .ThenByDescending(line => line.Id)
                              .Select(line => line.RecommendationId)
                              .FirstOrDefault() == recommendationId,
            cancellationToken);

    private static ValidationException Refused(string message) => new([new ValidationFailure("RecommendationId", message)]);

    /// <summary>The recommendations of <paramref name="lines"/>, by internal id.</summary>
    public static Task<Dictionary<int, Linked>> OfAsync(
        IApplicationDbContext db, IEnumerable<AssignmentAdviceLink> lines, CancellationToken cancellationToken) =>
        ReadAsync(db, lines.Select(line => line.RecommendationId).OfType<int>().Distinct().ToList(), cancellationToken);

    /// <summary>R18: the advice link of <paramref name="assignment"/>.</summary>
    public static AssignmentAdviceDto AdviceOf(
        AccountPortfolioAssignment assignment,
        IReadOnlyDictionary<int, Linked> recommendations,
        IReadOnlyDictionary<int, Guid> people)
    {
        var link = assignment.AdviceLinesLatestFirst().FirstOrDefault();
        var named = RecommendationOf(link, recommendations);
        return new AssignmentAdviceDto(
            assignment.AdviceStatus(named?.State).ToString(),
            named?.Recommendation,
            named?.Record,
            link?.Note,
            link is null ? null : new PersonRefDto(people[link.LinkedByUserId], link.LinkedByName),
            link?.LinkedAt);
    }

    public static Linked? RecommendationOf(AssignmentAdviceLink? line, IReadOnlyDictionary<int, Linked> recommendations) =>
        line?.RecommendationId is { } id ? recommendations[id] : null;

    /// <summary>The PublicIds of the people who added <paramref name="lines"/>, by internal id.</summary>
    public static async Task<Dictionary<int, Guid>> PeopleAsync(
        IApplicationDbContext db, IEnumerable<AssignmentAdviceLink> lines, CancellationToken cancellationToken)
    {
        var ids = lines.Select(line => line.LinkedByUserId).Distinct().ToList();
        return ids.Count == 0
            ? []
            : await db.Users.AsNoTracking()
                .Where(user => ids.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
    }

    private static async Task<Dictionary<int, Linked>> ReadAsync(
        IApplicationDbContext db, IReadOnlyList<int> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await db.AdviceRecords.AsNoTracking()
            .SelectMany(record => record.Recommendations)
            .Where(row => ids.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.AdviceRecordId, row.Action, row.PortfolioId })
            .ToListAsync(cancellationToken);
        var recordIds = rows.Select(row => row.AdviceRecordId).Distinct().ToList();
        var records = await db.AdviceRecords.AsNoTracking()
            .Where(record => recordIds.Contains(record.Id))
            .Select(record => new
            {
                record.Id,
                record.PublicId,
                record.Title,
                record.GivenOn,
                record.Status,
                Replaced = record.Status == AdviceRecordStatus.Given
                           && db.AdviceRecords.Any(later =>
                               later.ReplacesAdviceRecordId == record.Id && later.Status == AdviceRecordStatus.Given),
                Decision = record.Decisions.OrderByDescending(line => line.RecordedAt).ThenByDescending(line => line.Id)
                    .Select(line => (AdviceOutcome?)line.Outcome).FirstOrDefault()
            })
            .ToDictionaryAsync(record => record.Id, cancellationToken);
        var portfolioIds = rows.Select(row => row.PortfolioId).OfType<int>().Distinct().ToList();
        var portfolios = await db.Portfolios.AsNoTracking()
            .Where(portfolio => portfolioIds.Contains(portfolio.Id))
            .ToDictionaryAsync(
                portfolio => portfolio.Id,
                portfolio => new PortfolioRefDto(portfolio.PublicId, portfolio.Name),
                cancellationToken);

        return rows.ToDictionary(row => row.Id, row =>
        {
            var record = records[row.AdviceRecordId];
            return new Linked(
                row.Id,
                new RecommendationState(
                    row.Action,
                    row.PortfolioId,
                    record.Status == AdviceRecordStatus.Given && !record.Replaced,
                    record.GivenOn!.Value,
                    record.Decision),
                new LinkedRecommendationDto(
                    row.PublicId, row.Action.ToString(), row.PortfolioId is { } portfolio ? portfolios[portfolio] : null),
                new LinkedAdviceRecordDto(
                    record.PublicId, record.Title, record.GivenOn!.Value, record.Status.ToString(), record.Replaced,
                    record.Decision?.ToString()));
        });
    }
}
