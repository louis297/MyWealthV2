using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.FirmBankAccounts;

/// <summary>Fund-charges R22: a bank account of the firm itself. It has no bank connection and no feed.</summary>
public sealed record FirmBankAccountDto(
    Guid Id,
    Guid TenantId,
    string Currency,
    string BankName,
    string AccountName,
    string AccountNumber,
    bool IsActive,
    string RowVersion,
    DateTimeOffset Created)
{
    public static FirmBankAccountDto From(FirmBankAccount row, Tenant tenant) => new(
        row.PublicId, tenant.PublicId, row.Currency, row.BankName, row.AccountName, row.AccountNumber, row.IsActive,
        Convert.ToBase64String(row.RowVersion ?? []), row.Created);
}

public sealed record CreatedFirmBankAccountDto(Guid Id);

/// <summary>Fund-charges R22: the firm bank accounts of a tenant, sorted by currency, then active first, then newest
/// first.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFirmBankAccountsQuery(Guid TenantId, int Page = 1, int PageSize = 20, string? EnabledOnly = null)
    : IRequest<PagedList<FirmBankAccountDto>>;

public class GetFirmBankAccountsQueryValidator : AbstractValidator<GetFirmBankAccountsQuery>
{
    public GetFirmBankAccountsQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.EnabledOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("enabledOnly must be true or false.");
    }
}

public class GetFirmBankAccountsQueryHandler(IApplicationDbContext db)
    : IRequestHandler<GetFirmBankAccountsQuery, PagedList<FirmBankAccountDto>>
{
    public async Task<PagedList<FirmBankAccountDto>> Handle(GetFirmBankAccountsQuery request, CancellationToken cancellationToken)
    {
        var tenant = await ClientMoneyAccountLookup.TenantAsync(db, request.TenantId, cancellationToken);
        var query = db.FirmBankAccounts.AsNoTracking().Where(row => row.TenantId == tenant.Id);
        if (bool.TryParse(request.EnabledOnly, out var enabledOnly) && enabledOnly)
        {
            query = query.Where(row => row.IsActive);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(row => row.Currency).ThenByDescending(row => row.IsActive).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<FirmBankAccountDto>
        {
            Items = rows.Select(row => FirmBankAccountDto.From(row, tenant)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-charges R22: one firm bank account of a tenant.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public record GetFirmBankAccountByIdQuery(Guid TenantId, Guid Id) : IRequest<FirmBankAccountDto>;

public class GetFirmBankAccountByIdQueryHandler(IApplicationDbContext db) : IRequestHandler<GetFirmBankAccountByIdQuery, FirmBankAccountDto>
{
    public async Task<FirmBankAccountDto> Handle(GetFirmBankAccountByIdQuery request, CancellationToken cancellationToken)
    {
        var tenant = await ClientMoneyAccountLookup.TenantAsync(db, request.TenantId, cancellationToken);
        var row = await db.FirmBankAccounts.AsNoTracking()
                      .SingleOrDefaultAsync(account => account.TenantId == tenant.Id && account.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("Firm bank account", request.Id);
        return FirmBankAccountDto.From(row, tenant);
    }
}
