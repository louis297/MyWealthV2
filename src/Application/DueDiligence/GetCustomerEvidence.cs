using Microsoft.Extensions.Options;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-evidence R1, R28, R30, R31: <c>GET /users/customers/{customerId}/due-diligence/evidence</c>.
/// Not recorded: it holds no full number and no copy.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
public record GetCustomerEvidenceQuery(Guid CustomerId) : IRequest<CustomerEvidenceDto>;

public class GetCustomerEvidenceQueryHandler
    : IRequestHandler<GetCustomerEvidenceQuery, CustomerEvidenceDto>
{
    public Task<CustomerEvidenceDto> Handle(GetCustomerEvidenceQuery request, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
