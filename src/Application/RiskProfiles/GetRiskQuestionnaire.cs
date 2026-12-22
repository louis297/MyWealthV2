using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R1, R7, R14: <c>GET /tenants/{tenantId}/risk-questionnaire</c>, the current version, and
/// <c>GET …/versions/{number}</c>, the version with <paramref name="Number"/>.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
public record GetRiskQuestionnaireQuery(Guid TenantId, int? Number = null) : IRequest<RiskQuestionnaireDto>;

public class GetRiskQuestionnaireQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetRiskQuestionnaireQuery, RiskQuestionnaireDto>
{
    public async Task<RiskQuestionnaireDto> Handle(GetRiskQuestionnaireQuery request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var version = request.Number is { } number
            ? await RiskQuestionnaireReader.VersionAsync(db, tenant.Id, number, cancellationToken)
              ?? throw new NotFoundException("Risk questionnaire version", number)
            : await RiskQuestionnaireReader.CurrentAsync(db, tenant.Id, cancellationToken);
        return RiskQuestionnaireDto.From(version);
    }
}
