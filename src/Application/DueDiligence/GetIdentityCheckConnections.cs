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

public class GetIdentityCheckConnectionsQueryHandler(IApplicationDbContext db, IIdentityCheckConnections connections)
    : IRequestHandler<GetIdentityCheckConnectionsQuery, PagedList<IdentityCheckConnectionDto>>
{
    private const int DefaultPageSize = 20;

    public async Task<PagedList<IdentityCheckConnectionDto>> Handle(
        GetIdentityCheckConnectionsQuery request,
        CancellationToken cancellationToken)
    {
        var names = connections.All.Select(connection => connection.Name).ToList();
        var states = await db.IdentityCheckConnectionStates.AsNoTracking()
            .Where(state => names.Contains(state.Connection))
            .ToDictionaryAsync(state => state.Connection, cancellationToken);
        var items = connections.All
            .OrderBy(connection => connection.Name, StringComparer.Ordinal)
            .Select(connection => new IdentityCheckConnectionDto(
                connection.Name,
                connection.Adapter,
                connection.Country,
                Domain.Instruments.Countries.NameOf(connection.Country),
                states.TryGetValue(connection.Name, out var state)
                    ? new IdentityCheckSendsDto(state.LastSucceededAt, state.LastFailedAt, state.LastFailure?.ToString())
                    : null))
            .ToList();
        return new PagedList<IdentityCheckConnectionDto>
        {
            Items = items,
            Page = 1,
            PageSize = Math.Max(DefaultPageSize, items.Count),
            TotalCount = items.Count
        };
    }
}
