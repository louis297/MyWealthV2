using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R12, R35: <c>GET /tenants/{tenantId}/disclosure-statement</c>, the current version.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetDisclosureStatementQuery(Guid TenantId) : IRequest<DisclosureStatementDto>;

public class GetDisclosureStatementQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetDisclosureStatementQuery, DisclosureStatementDto>
{
    public Task<DisclosureStatementDto> Handle(GetDisclosureStatementQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser} {time}");
}

/// <summary>Advice-disclosure R1, R35: <c>GET …/disclosure-statement/versions/{number}</c>.</summary>
[Authorize(Policy = Policies.TenantsManage + "," + Policies.AdviceRead)]
public record GetDisclosureStatementVersionQuery(Guid TenantId, int Number) : IRequest<DisclosureStatementVersionDto>;

public class GetDisclosureStatementVersionQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDisclosureStatementVersionQuery, DisclosureStatementVersionDto>
{
    public Task<DisclosureStatementVersionDto> Handle(
        GetDisclosureStatementVersionQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{db} {currentUser}");
}
