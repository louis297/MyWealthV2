using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R12, R37: <c>GET /users/customers/{customerId}/disclosures/{disclosureId}</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerDisclosureLineQuery(Guid CustomerId, Guid DisclosureId) : IRequest<DisclosureLineDto>;

public class GetCustomerDisclosureLineQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerDisclosureLineQuery, DisclosureLineDto>
{
    public Task<DisclosureLineDto> Handle(GetCustomerDisclosureLineQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}
