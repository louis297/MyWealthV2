using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections R1, R5, R10: <c>GET /tenants/{tenantId}/projection-assumptions</c>, the current version, and
/// <c>GET …/versions/{number}</c>, the version with <paramref name="Number"/>.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetProjectionAssumptionsQuery(Guid TenantId, int? Number = null) : IRequest<ProjectionAssumptionsDto>;

public class GetProjectionAssumptionsQueryHandler : IRequestHandler<GetProjectionAssumptionsQuery, ProjectionAssumptionsDto>
{
    public Task<ProjectionAssumptionsDto> Handle(GetProjectionAssumptionsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
