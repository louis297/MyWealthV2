using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Accounts.Queries.GetAccountById;

[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountByIdQuery(Guid Id) : IRequest<AccountDto>;

public class GetAccountByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountByIdQuery, AccountDto>
{
    public async Task<AccountDto> Handle(GetAccountByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await AccountScope.ReadableWithOwner(db, currentUser).AsNoTracking()
                      .SingleOrDefaultAsync(owned => owned.Account.PublicId == request.Id, cancellationToken)
                  ?? throw new NotFoundException("Account", request.Id);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(tenant => tenant.Id == row.Account.TenantId, cancellationToken);

        var cashBalance = await TransactionCash.SumAsync(db, row.Account.Id, cancellationToken);
        var reserved = await AccountCash.ReservedAsync(db, row.Account.Id, cancellationToken);
        var closures = await AccountClosureReader.LatestAsync(db, [row.Account.Id], cancellationToken);
        var accrued = await Interest.Accruals.AccruedInterest.UnpostedAsync(db, [row.Account.Id], cancellationToken);
        var unsettled = await AccountCash.UnsettledAsync(db, row.Account.Id, cancellationToken);
        var dividends = await CorporateActions.PendingDividends.CountAsync(db, [row.Account.Id], cancellationToken);
        var advisoryFee = await AdvisoryFees.Accruals.AccruedAdvisoryFee.UncollectedAsync(db, [row.Account.Id], cancellationToken);
        var unpaidFee = await AccountCash.UnpaidAdvisoryFeeAsync(db, row.Account.Id, cancellationToken);
        var reservedUnits = await DealingReservations.ReservedUnitsAsync(db, [row.Account.Id], cancellationToken);
        return AccountDto.From(
            row, tenant, cashBalance, reserved, closures.GetValueOrDefault(row.Account.Id),
            accrued.GetValueOrDefault(row.Account.Id), unsettled, dividends.GetValueOrDefault(row.Account.Id),
            advisoryFee.GetValueOrDefault(row.Account.Id), unpaidFee, reservedUnits[row.Account.Id]);
    }
}
