using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R1, R20, R21: <c>GET /users/customers/{customerId}/due-diligence</c>.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetCustomerDueDiligenceQuery(Guid CustomerId) : IRequest<DueDiligenceDto>;

public class GetCustomerDueDiligenceQueryHandler
    : IRequestHandler<GetCustomerDueDiligenceQuery, DueDiligenceDto>
{
    public Task<DueDiligenceDto> Handle(GetCustomerDueDiligenceQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
