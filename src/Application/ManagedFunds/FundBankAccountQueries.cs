using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>Managed funds R17: the bank accounts of one fund, sorted by currency, then active first, then newest first.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFundBankAccountsQuery(Guid TenantId, Guid FundId, int Page = 1, int PageSize = 20, string? EnabledOnly = null)
    : IRequest<PagedList<ClientMoneyAccountDto>>;

public class GetFundBankAccountsQueryValidator : AbstractValidator<GetFundBankAccountsQuery>
{
    public GetFundBankAccountsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.EnabledOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("enabledOnly must be true or false.");
    }
}

public class GetFundBankAccountsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetFundBankAccountsQuery, PagedList<ClientMoneyAccountDto>>
{
    public async Task<PagedList<ClientMoneyAccountDto>> Handle(GetFundBankAccountsQuery request, CancellationToken cancellationToken)
    {
        var (tenant, fund) = await ManagedFundLookup.FindAsync(db, request.TenantId, request.FundId, cancellationToken);
        var query = db.ClientMoneyAccounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id);
        if (bool.TryParse(request.EnabledOnly, out var enabledOnly) && enabledOnly)
        {
            query = query.Where(row => row.IsActive);
        }

        return await ClientMoneyAccountLookup.PageAsync(
            db, query, (row, cursor) => ClientMoneyAccountDto.From(row, tenant, cursor, fund.PublicId), request.Page, request.PageSize,
            cancellationToken);
    }
}

[Authorize(Policy = Policies.TenantsManage)]
public record GetFundBankAccountByIdQuery(Guid TenantId, Guid FundId, Guid Id) : IRequest<ClientMoneyAccountDto>;

public class GetFundBankAccountByIdQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetFundBankAccountByIdQuery, ClientMoneyAccountDto>
{
    public async Task<ClientMoneyAccountDto> Handle(GetFundBankAccountByIdQuery request, CancellationToken cancellationToken)
    {
        var (tenant, fund) = await ManagedFundLookup.FindAsync(db, request.TenantId, request.FundId, cancellationToken);
        var row = await ManagedFundLookup.BankAccountAsync(db, request.TenantId, request.FundId, request.Id, cancellationToken);
        var cursor = await db.BankFeedCursors.AsNoTracking()
            .SingleOrDefaultAsync(feed => feed.ClientMoneyAccountId == row.Id, cancellationToken);
        return ClientMoneyAccountDto.From(row, tenant, cursor, fund.PublicId);
    }
}
