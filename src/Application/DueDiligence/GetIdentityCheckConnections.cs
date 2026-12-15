using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-identity-checks R7: the configured identity check connections with the state of their last
/// send, every entry on page 1.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public sealed record GetIdentityCheckConnectionsQuery : IRequest<PagedList<IdentityCheckConnectionDto>>;

/// <summary>A connection as the platform may show it: never its URL, key or timeout. <see cref="Checks"/> is the
/// state of its last send, null until the first check was tried.</summary>
public sealed record IdentityCheckConnectionDto(
    string Name,
    string Adapter,
    string Country,
    string? CountryName,
    IdentityCheckSendsDto? Checks);

/// <summary>R22: the last send. The failure is a name of <c>IdentityCheckFailure</c>, never a message of the
/// provider.</summary>
public sealed record IdentityCheckSendsDto(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

public class GetIdentityCheckConnectionsQueryHandler
    : IRequestHandler<GetIdentityCheckConnectionsQuery, PagedList<IdentityCheckConnectionDto>>
{
    public Task<PagedList<IdentityCheckConnectionDto>> Handle(
        GetIdentityCheckConnectionsQuery request,
        CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
