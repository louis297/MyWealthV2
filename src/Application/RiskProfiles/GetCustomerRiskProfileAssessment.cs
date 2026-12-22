using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R2, R28, R30: <c>GET /users/customers/{customerId}/risk-profile/assessments/{assessmentId}</c>. A
/// withdrawn assessment is read as any other.</summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetCustomerRiskProfileAssessmentQuery(Guid CustomerId, Guid AssessmentId) : IRequest<RiskProfileAssessmentDto>;

public class GetCustomerRiskProfileAssessmentQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCustomerRiskProfileAssessmentQuery, RiskProfileAssessmentDto>
{
    public async Task<RiskProfileAssessmentDto> Handle(
        GetCustomerRiskProfileAssessmentQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var lines = await RiskProfileReader.LinesAsync(db, customer, cancellationToken);
        var line = lines.SingleOrDefault(row => row.Id == request.AssessmentId)
                   ?? throw new NotFoundException("Risk profile assessment", request.AssessmentId);
        return await RiskProfileReader.ItemAsync(db, customer, line, cancellationToken);
    }
}
