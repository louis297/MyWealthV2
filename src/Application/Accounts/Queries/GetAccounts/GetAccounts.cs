using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Accounts.Queries.GetAccounts;

[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? EnabledOnly = null,
    string? Search = null,
    Guid? TenantId = null,
    Guid? CustomerId = null,
    string? Type = null,
    string? CustodyMode = null,
    string? DepositReference = null,
    string? HasUnpaidAdvisoryFee = null,
    string? Status = null,
    Guid? ManagedFundId = null) : IRequest<PagedList<AccountDto>>;

public class GetAccountsQueryValidator : AbstractValidator<GetAccountsQuery>
{
    public GetAccountsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.EnabledOnly)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("enabledOnly must be true or false.");
        RuleFor(query => query.HasUnpaidAdvisoryFee)
            .Must(value => value is null || bool.TryParse(value, out _))
            .WithMessage("HasUnpaidAdvisoryFee must be true or false.");
        RuleFor(query => query.Type)
            .Must(type => type is null || Enum.TryParse<AccountType>(type, ignoreCase: false, out _))
            .WithMessage("Type must be an account type name.");
        // Accounts-list-filters R6: the exact enum names; any other value, an empty one too, is refused.
        RuleFor(query => query.Status)
            .Must(status => status is null || Enum.GetNames<AccountStatus>().Contains(status))
            .WithMessage("Status must be Open or Closed.");
        RuleFor(query => query.CustodyMode)
            .Must(custodyMode => custodyMode is null || Enum.GetNames<CustodyMode>().Contains(custodyMode))
            .WithMessage("CustodyMode must be External or Custodial.");
        RuleFor(query => query.ManagedFundId)
            .Must((query, managedFundId) => managedFundId is null || query.CustomerId is null)
            .WithMessage("ManagedFundId cannot be combined with CustomerId.");

        When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId)
                .NotEmpty()
                .WithMessage("TenantId is required.");
        });
        When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            RuleFor(query => query.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set.");
        });
    }
}

public class GetAccountsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountsQuery, PagedList<AccountDto>>
{
    public async Task<PagedList<AccountDto>> Handle(
        GetAccountsQuery request,
        CancellationToken cancellationToken)
    {
        int tenantId;
        if (currentUser.Role == UserRole.SystemAdmin)
        {
            var tenant = await db.Tenants.AsNoTracking()
                             .SingleOrDefaultAsync(row => row.PublicId == request.TenantId, cancellationToken)
                         ?? throw new NotFoundException("Tenant", request.TenantId!);
            tenantId = tenant.Id;
        }
        else
        {
            tenantId = currentUser.TenantId
                       ?? throw new NotFoundException("Tenant", "current");
        }

        // Managed-funds R14: the accounts of one fund, or the Accounts of Customers, never both in one list. A fund the
        // caller cannot see has none.
        var accounts = AccountScope.ReadableWithOwner(db, currentUser).AsNoTracking()
            .Where(row => row.Account.TenantId == tenantId);
        accounts = request.ManagedFundId is { } fundPublicId
            ? accounts.Where(row => row.Fund!.PublicId == fundPublicId)
            : accounts.Where(row => row.Account.CustomerId != null);
        var query =
            from row in accounts
            join tenant in db.Tenants.AsNoTracking() on row.Account.TenantId equals tenant.Id
            select new { owned = row, account = row.Account, tenant, customer = row.Customer };

        if (bool.TryParse(request.EnabledOnly, out var enabledOnly) && enabledOnly)
        {
            query = query.Where(row => row.account.IsActive);
        }

        // Accounts-list-filters R6: combined with enabledOnly and every other filter by "and".
        if (request.Status is not null)
        {
            var status = Enum.Parse<AccountStatus>(request.Status);
            query = query.Where(row => row.account.Status == status);
        }

        if (request.CustomerId is { } customerPublicId)
        {
            query = query.Where(row => row.customer!.PublicId == customerPublicId);
        }

        if (request.Type is not null && Enum.TryParse<AccountType>(request.Type, ignoreCase: false, out var type))
        {
            query = query.Where(row => row.account.Type == type);
        }

        if (request.CustodyMode is not null)
        {
            var custodyMode = Enum.Parse<CustodyMode>(request.CustodyMode);
            query = query.Where(row => row.account.CustodyMode == custodyMode);
        }

        // Advisory-fee-collection R26: the accounts with, or without, an unpaid advisory fee.
        if (request.HasUnpaidAdvisoryFee is not null)
        {
            var owing = bool.Parse(request.HasUnpaidAdvisoryFee);
            query = query.Where(row => db.AdvisoryFeeCharges.Any(charge =>
                charge.AccountId == row.account.Id && charge.CollectedAmount + charge.WaivedAmount < charge.Amount) == owing);
        }

        // Deposit matching R37: exact, after trim and upper-casing; a value that is not a valid reference finds nothing.
        if (request.DepositReference is not null)
        {
            if (!DepositReference.TryParse(request.DepositReference.Trim().ToUpperInvariant(), out var reference))
            {
                query = query.Where(_ => false);
            }
            else
            {
                query = query.Where(row => row.account.DepositReference! == reference);
            }
        }

        // Accounts-list-filters R5: the account's name, the Customer's name, or the account's id; inside the scope above.
        var search = request.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            if (Guid.TryParse(search, out var publicId))
            {
                query = query.Where(row =>
                    row.account.PublicId == publicId
                    || row.account.Name.Contains(search)
                    || row.customer!.Name.Contains(search));
            }
            else
            {
                query = query.Where(row => row.account.Name.Contains(search) || row.customer!.Name.Contains(search));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        // Accounts-list-filters R7: a complete order, so a page holds the same rows on every call.
        // A fund has one account per currency (managed-funds R14).
        var ordered = request.ManagedFundId is not null
            ? query.OrderBy(row => row.account.Currency)
            : query.OrderBy(row => row.account.Name)
                .ThenBy(row => row.customer!.Name)
                .ThenBy(row => row.account.Type)
                .ThenBy(row => row.account.Id);
        var items = await ordered
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var accountIds = items.Select(row => row.account.Id).Distinct().ToList();
        var cashBalances = accountIds.Count == 0
            ? new Dictionary<int, decimal>()
            : await (
                from leg in db.TransactionCashLegs.AsNoTracking()
                where accountIds.Contains(leg.AccountId)
                group leg by leg.AccountId
                into grouped
                select new { AccountId = grouped.Key, Sum = grouped.Sum(leg => leg.Amount) }
            ).ToDictionaryAsync(row => row.AccountId, row => row.Sum, cancellationToken);

        var reserved = await AccountCash.ReservedAsync(db, accountIds, cancellationToken);
        var unsettled = await AccountCash.UnsettledAsync(db, accountIds, cancellationToken);
        var closures = await AccountClosureReader.LatestAsync(db, accountIds, cancellationToken);
        var accrued = await Interest.Accruals.AccruedInterest.UnpostedAsync(db, accountIds, cancellationToken);
        var dividends = await CorporateActions.PendingDividends.CountAsync(db, accountIds, cancellationToken);
        var advisoryFees = await AdvisoryFees.Accruals.AccruedAdvisoryFee.UncollectedAsync(db, accountIds, cancellationToken);
        var unpaidFees = await AccountCash.UnpaidAdvisoryFeeAsync(db, accountIds, cancellationToken);
        var reservedUnits = await DealingReservations.ReservedUnitsAsync(db, accountIds, cancellationToken);

        return new PagedList<AccountDto>
        {
            Items = items.Select(row => AccountDto.From(
                row.owned,
                row.tenant,
                cashBalances.GetValueOrDefault(row.account.Id),
                reserved.GetValueOrDefault(row.account.Id),
                closures.GetValueOrDefault(row.account.Id),
                accrued.GetValueOrDefault(row.account.Id),
                unsettled.GetValueOrDefault(row.account.Id),
                dividends.GetValueOrDefault(row.account.Id),
                advisoryFees.GetValueOrDefault(row.account.Id),
                unpaidFees.GetValueOrDefault(row.account.Id),
                reservedUnits[row.account.Id])).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}
