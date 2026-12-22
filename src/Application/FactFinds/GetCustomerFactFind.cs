using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R1, R23, R24: <c>GET /users/customers/{customerId}/fact-find</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerFactFindQuery(Guid CustomerId) : IRequest<FactFindDto>;

public class GetCustomerFactFindQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerFactFindQuery, FactFindDto>
{
    public async Task<FactFindDto> Handle(GetCustomerFactFindQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        return await FactFindReader.ReadAsync(db, customer, cancellationToken);
    }
}
