using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R1, R23, R24: <c>GET /users/customers/{customerId}/fact-find</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerFactFindQuery(Guid CustomerId) : IRequest<FactFindDto>;

public class GetCustomerFactFindQueryHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMarketData marketData,
    IFxRate fxRates,
    ICurrencyCatalog currencies,
    TimeProvider time)
    : IRequestHandler<GetCustomerFactFindQuery, FactFindDto>
{
    public async Task<FactFindDto> Handle(GetCustomerFactFindQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var netWorth = await NetWorthReader.ReadAsync(
            db, marketData, fxRates, currencies, time, customer.TenantId!.Value, customer.Id, assignedAdviserId: AccountScope.AssignedAdviserInternalId(currentUser), cancellationToken);
        return await FactFindReader.ReadAsync(db, customer, netWorth, cancellationToken);
    }
}
