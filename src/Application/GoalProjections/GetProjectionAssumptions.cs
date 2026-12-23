using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections R1, R5, R10: <c>GET /tenants/{tenantId}/projection-assumptions</c>, the current version, and
/// <c>GET …/versions/{number}</c>, the version with <paramref name="Number"/>.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetProjectionAssumptionsQuery(Guid TenantId, int? Number = null) : IRequest<ProjectionAssumptionsDto>;

public class GetProjectionAssumptionsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetProjectionAssumptionsQuery, ProjectionAssumptionsDto>
{
    public async Task<ProjectionAssumptionsDto> Handle(
        GetProjectionAssumptionsQuery request, CancellationToken cancellationToken)
    {
        var tenant = await RiskQuestionnaireReader.TenantAsync(db, currentUser, request.TenantId, cancellationToken);
        var version = request.Number is { } number
            ? await CurrentProjectionAssumptions.VersionAsync(db, tenant.Id, number, cancellationToken)
              ?? throw new NotFoundException("Projection assumptions version", number)
            : await CurrentProjectionAssumptions.ReadAsync(db, tenant.Id, cancellationToken);
        return ProjectionAssumptionsDto.From(
            version, await CurrentRiskProfiles.NamesAsync(db, tenant.Id, cancellationToken));
    }
}
