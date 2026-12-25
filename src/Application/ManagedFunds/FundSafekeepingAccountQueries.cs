using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.SafekeepingAccounts;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R18: the safekeeping accounts of one fund, sorted by currency, then active first, then newest
/// first.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFundSafekeepingAccountsQuery(Guid TenantId, Guid FundId, int Page = 1, int PageSize = 20)
    : IRequest<PagedList<SafekeepingAccountDto>>;

public class GetFundSafekeepingAccountsQueryValidator : AbstractValidator<GetFundSafekeepingAccountsQuery>
{
    public GetFundSafekeepingAccountsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetFundSafekeepingAccountsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetFundSafekeepingAccountsQuery, PagedList<SafekeepingAccountDto>>
{
    public async Task<PagedList<SafekeepingAccountDto>> Handle(GetFundSafekeepingAccountsQuery request, CancellationToken cancellationToken)
    {
        var (_, fund) = await ManagedFundLookup.FindAsync(db, request.TenantId, request.FundId, cancellationToken);
        return await SafekeepingAccountLookup.PageAsync(
            db,
            db.SafekeepingAccounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id),
            (row, cursor) => SafekeepingAccountDto.From(row, cursor, fund.PublicId),
            request.Page,
            request.PageSize,
            cancellationToken);
    }
}

[Authorize(Policy = Policies.TenantsManage)]
public record GetFundSafekeepingAccountByIdQuery(Guid TenantId, Guid FundId, Guid Id) : IRequest<SafekeepingAccountDto>;

public class GetFundSafekeepingAccountByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetFundSafekeepingAccountByIdQuery, SafekeepingAccountDto>
{
    public async Task<SafekeepingAccountDto> Handle(GetFundSafekeepingAccountByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await ManagedFundLookup.SafekeepingAccountAsync(db, request.TenantId, request.FundId, request.Id, cancellationToken);
        var cursor = await db.CustodianFeedCursors.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(feed => feed.SafekeepingAccountId == row.Id, cancellationToken);
        return SafekeepingAccountDto.From(row, cursor, request.FundId);
    }
}
