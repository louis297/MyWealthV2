using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R2, R27 to R29: <c>GET /users/customers/{customerId}/risk-profile</c>. A Customer with no assessment
/// reads as an empty list, not as a 404.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerRiskProfileQuery(Guid CustomerId) : IRequest<CustomerRiskProfileDto>;

public class GetCustomerRiskProfileQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerRiskProfileQuery, CustomerRiskProfileDto>
{
    public async Task<CustomerRiskProfileDto> Handle(GetCustomerRiskProfileQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var lines = await RiskProfileReader.LinesAsync(db, customer, cancellationToken);
        var current = lines.SingleOrDefault(line => line.Current);
        return new CustomerRiskProfileDto(
            current is null ? null : await RiskProfileReader.ItemAsync(db, customer, current, cancellationToken),
            lines,
            await RiskQuestionnaireReader.CurrentNumberAsync(db, customer.TenantId!.Value, cancellationToken));
    }
}
