using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R24 to R28, R36: <c>GET /users/customers/{customerId}/disclosures</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerDisclosuresQuery(Guid CustomerId) : IRequest<CustomerDisclosuresDto>;

public class GetCustomerDisclosuresQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetCustomerDisclosuresQuery, CustomerDisclosuresDto>
{
    public Task<CustomerDisclosuresDto> Handle(GetCustomerDisclosuresQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser} {time}");
}
