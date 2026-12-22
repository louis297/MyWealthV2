using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Advice-records R41, fact-finds R34: <c>GET /users/customers/{customerId}/fact-find/versions/{number}</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerFactFindVersionQuery(Guid CustomerId, int Number) : IRequest<FactFindVersionDto>;

public class GetCustomerFactFindVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerFactFindVersionQuery, FactFindVersionDto>
{
    public async Task<FactFindVersionDto> Handle(GetCustomerFactFindVersionQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        return await FactFindReader.ReadVersionAsync(db, customer, request.Number, cancellationToken);
    }
}
