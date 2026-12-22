using System.Text.Json.Serialization;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolioAssignments;

/// <summary>Advice-assignments R19: an assignment the account has or had. A holder of <c>advice.read</c> also reads the advice
/// link and its lines; for another caller both are left out (R18).</summary>
public sealed record PortfolioAssignmentDto(
    Guid Id,
    PortfolioRefDto Portfolio,
    string Status,
    DateTimeOffset AssignedAt,
    PersonRefDto? AssignedBy,
    AssignmentRemovalDto? Removed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AssignmentAdviceDto? Advice,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<AssignmentAdviceLineDto>? AdviceLines);

/// <summary>Each part is null for an assignment that was removed before it was kept (R17).</summary>
public sealed record AssignmentRemovalDto(DateTimeOffset? At, PersonRefDto? By, string? Kind);

public sealed record AssignmentAdviceLineDto(
    Guid? RecommendationId, LineAdviceRecordDto? AdviceRecord, string? Note, PersonRefDto LinkedBy, DateTimeOffset LinkedAt);

public sealed record LineAdviceRecordDto(Guid Id, string Title);

/// <summary>Advice-assignments R1, R19: <c>GET /accounts/{id}/portfolio/assignments</c>.</summary>
[Authorize(Policy = Policies.PortfoliosRead + "," + Policies.AdviceRead)]
public sealed record GetAccountPortfolioAssignmentsQuery(Guid AccountId) : IRequest<IReadOnlyList<PortfolioAssignmentDto>>;

public class GetAccountPortfolioAssignmentsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountPortfolioAssignmentsQuery, IReadOnlyList<PortfolioAssignmentDto>>
{
    public async Task<IReadOnlyList<PortfolioAssignmentDto>> Handle(
        GetAccountPortfolioAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var accountId = await AccountScope.ManagedAccounts(db, currentUser)
            .Where(row => row.PublicId == request.AccountId)
            .Select(row => (int?)row.Id)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Account", request.AccountId);
        var assignments = await db.AccountPortfolioAssignments.AsNoTracking()
            .Include(row => row.AdviceLines)
            .Where(row => row.AccountId == accountId)
            .OrderBy(row => row.Status == AssignmentStatus.Active ? 0 : 1)
            .ThenByDescending(row => row.AssignedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);

        var portfolioIds = assignments.Select(row => row.PortfolioId).Distinct().ToList();
        var portfolios = await db.Portfolios.AsNoTracking()
            .Where(row => portfolioIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => new PortfolioRefDto(row.PublicId, row.Name), cancellationToken);
        var callers = await CallersAsync(assignments, cancellationToken);
        var readsAdvice = currentUser.Holds(Policies.AdviceRead);
        var lines = readsAdvice ? assignments.SelectMany(row => row.AdviceLines).ToList() : [];
        var recommendations = await AdviceLinkReader.OfAsync(db, lines, cancellationToken);
        var people = await AdviceLinkReader.PeopleAsync(db, lines, cancellationToken);

        return assignments.Select(row => new PortfolioAssignmentDto(
            row.PublicId,
            portfolios[row.PortfolioId],
            row.Status.ToString(),
            row.AssignedAt,
            Caller(row.AssignedBy),
            row.Status == AssignmentStatus.Active
                ? null
                : new AssignmentRemovalDto(row.RemovedAt, Caller(row.RemovedBy), row.RemovalKind?.ToString()),
            readsAdvice ? AdviceLinkReader.AdviceOf(row, recommendations, people) : null,
            readsAdvice ? row.AdviceLinesLatestFirst().Select(Line).ToList() : null)).ToList();

        PersonRefDto? Caller(string? stored) => Guid.TryParse(stored, out var id) ? callers.GetValueOrDefault(id) : null;

        AssignmentAdviceLineDto Line(AssignmentAdviceLink line)
        {
            var named = AdviceLinkReader.RecommendationOf(line, recommendations);
            return new AssignmentAdviceLineDto(
                named?.Recommendation.Id,
                named is null ? null : new LineAdviceRecordDto(named.Record.Id, named.Record.Title),
                line.Note,
                new PersonRefDto(people[line.LinkedByUserId], line.LinkedByName),
                line.LinkedAt);
        }
    }

    /// <summary>R19: the people who assigned and removed, with the name of today. A stored text that is no person of the platform
    /// has none.</summary>
    private async Task<Dictionary<Guid, PersonRefDto>> CallersAsync(
        IEnumerable<AccountPortfolioAssignment> assignments, CancellationToken cancellationToken)
    {
        var ids = assignments.SelectMany(row => new[] { row.AssignedBy, row.RemovedBy })
            .Select(stored => Guid.TryParse(stored, out var id) ? id : (Guid?)null)
            .OfType<Guid>().Distinct().ToList();
        return await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => ids.Contains(user.PublicId))
            .ToDictionaryAsync(user => user.PublicId, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
    }
}
