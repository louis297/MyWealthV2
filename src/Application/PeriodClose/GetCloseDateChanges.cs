using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.PeriodClose;

/// <summary>Period-close R30: the close date changes of the caller's Tenant, newest first.</summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
public sealed record GetCloseDateChangesQuery(int Page = 1, int PageSize = 20, Guid? TenantId = null)
    : IRequest<PagedList<CloseDateChangeDto>>;

/// <summary>Period-close R30: one close date change of the caller's Tenant.</summary>
[Authorize(Policy = Policies.PeriodCloseManage)]
public sealed record GetCloseDateChangeByIdQuery(Guid Id) : IRequest<CloseDateChangeDto>;

public class GetCloseDateChangesQueryValidator : AbstractValidator<GetCloseDateChangesQuery>
{
    public GetCloseDateChangesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TenantId).Null().WithMessage("TenantId cannot be set.");
    }
}

public class GetCloseDateChangesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCloseDateChangesQuery, PagedList<CloseDateChangeDto>>
{
    public async Task<PagedList<CloseDateChangeDto>> Handle(GetCloseDateChangesQuery request, CancellationToken cancellationToken)
    {
        var query = CloseDateChanges.Scope(db, currentUser);
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(change => change.ChangedAt)
            .ThenByDescending(change => change.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<CloseDateChangeDto>
        {
            Items = await CloseDateChanges.ToDtosAsync(db, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

public class GetCloseDateChangeByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCloseDateChangeByIdQuery, CloseDateChangeDto>
{
    public async Task<CloseDateChangeDto> Handle(GetCloseDateChangeByIdQuery request, CancellationToken cancellationToken)
    {
        // R1: a record of another Tenant is a 404, as a missing one is.
        var row = await CloseDateChanges.Scope(db, currentUser)
                      .SingleOrDefaultAsync(change => change.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("CloseDateChange", request.Id);
        return (await CloseDateChanges.ToDtosAsync(db, [row], cancellationToken)).Single();
    }
}

internal static class CloseDateChanges
{
    /// <summary>R1: the records of the caller's Tenant.</summary>
    public static IQueryable<CloseDateChange> Scope(IApplicationDbContext db, ICurrentUser currentUser)
    {
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        return db.CloseDateChanges.AsNoTracking().Where(change => change.TenantId == tenantId);
    }

    public static async Task<IReadOnlyList<CloseDateChangeDto>> ToDtosAsync(
        IApplicationDbContext db,
        IReadOnlyList<CloseDateChange> rows,
        CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.ChangedByUserId).Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
        return rows.Select(row => new CloseDateChangeDto(
                row.PublicId,
                row.Kind.ToString(),
                row.ClosedThroughBefore,
                row.ClosedThroughAfter,
                row.Note,
                people[row.ChangedByUserId],
                row.ChangedAt))
            .ToList();
    }
}
