using System.Text.Json;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review §8.1: the item of a reason. Loads what the items of a set of reasons name: the advice records, the
/// accounts of the assignments, the people and the decisions.</summary>
internal sealed class AdviceReviewReasonView
{
    private readonly IReadOnlyDictionary<int, ReasonAdviceRecordDto> _records;
    private readonly IReadOnlyDictionary<int, ReasonAccountDto> _accounts;
    private readonly IReadOnlyDictionary<int, Guid> _people;
    private readonly IReadOnlyDictionary<int, Guid> _decisions;

    private AdviceReviewReasonView(
        IReadOnlyDictionary<int, ReasonAdviceRecordDto> records,
        IReadOnlyDictionary<int, ReasonAccountDto> accounts,
        IReadOnlyDictionary<int, Guid> people,
        IReadOnlyDictionary<int, Guid> decisions)
    {
        _records = records;
        _accounts = accounts;
        _people = people;
        _decisions = decisions;
    }

    public static async Task<AdviceReviewReasonView> CreateAsync(
        IApplicationDbContext db, IReadOnlyCollection<AdviceReviewReason> reasons, CancellationToken cancellationToken)
    {
        var recordIds = Ids(reason => reason.AdviceRecordId, reason => reason.ClosedByAdviceRecordId);
        var records = await db.AdviceRecords.AsNoTracking()
            .Where(record => recordIds.Contains(record.Id))
            .ToDictionaryAsync(
                record => record.Id,
                record => new ReasonAdviceRecordDto(record.PublicId, record.Title, record.GivenOn),
                cancellationToken);
        var assignmentIds = Ids(reason => reason.AssignmentId);
        var accounts = await db.AccountPortfolioAssignments.AsNoTracking()
            .Where(assignment => assignmentIds.Contains(assignment.Id))
            .Join(db.Accounts.AsNoTracking(), assignment => assignment.AccountId, account => account.Id,
                (assignment, account) => new { assignment.Id, account.PublicId, account.Name })
            .ToDictionaryAsync(row => row.Id, row => new ReasonAccountDto(row.PublicId, row.Name), cancellationToken);
        var userIds = Ids(reason => reason.RaisedByUserId);
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.PublicId, cancellationToken);
        var decisionIds = Ids(reason => reason.ClosedByDecisionId);
        var decisions = await db.AdviceReviewDecisions.AsNoTracking()
            .Where(decision => decisionIds.Contains(decision.Id))
            .ToDictionaryAsync(decision => decision.Id, decision => decision.PublicId, cancellationToken);
        return new AdviceReviewReasonView(records, accounts, people, decisions);

        List<int> Ids(params Func<AdviceReviewReason, int?>[] of) =>
            reasons.SelectMany(reason => of.Select(id => id(reason))).OfType<int>().Distinct().ToList();
    }

    public AdviceReviewReasonDto Item(AdviceReviewReason reason) => new(
        reason.PublicId,
        reason.Kind.ToString(),
        reason.Status.ToString(),
        reason.RaisedAt,
        reason.RaisedByUserId is { } person ? new PersonRefDto(_people[person], reason.RaisedByName!) : null,
        reason.Note,
        reason.AdviceRecordId is { } record ? _records[record] : null,
        reason.AssignmentId is { } assignment ? _accounts[assignment] : null,
        reason.DetailJson is { } detail ? JsonSerializer.Deserialize<JsonElement>(detail) : null,
        Closed(reason));

    /// <summary>R26 to R29: what closed it, or null for an open reason.</summary>
    private AdviceReviewClosedDto? Closed(AdviceReviewReason reason) =>
        reason.ClosedHow is not { } how
            ? null
            : new AdviceReviewClosedDto(
                how.ToString(),
                new AdviceReviewCloserDto(Guid.TryParse(reason.ClosedBy, out var by) ? by : null, reason.ClosedByName!),
                reason.ClosedAt!.Value,
                reason.ClosedByAdviceRecordId is { } record
                    ? new ClosingAdviceRecordDto(_records[record].Id, _records[record].Title)
                    : null,
                reason.ClosedByDecisionId is { } decision ? _decisions[decision] : null);
}
