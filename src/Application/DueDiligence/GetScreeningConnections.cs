using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-screening R7: the configured screening connections with the state of their last send, every
/// entry on page 1.</summary>
[Authorize(Policy = Policies.TenantsManage)]
public sealed record GetScreeningConnectionsQuery : IRequest<PagedList<ScreeningConnectionDto>>;

/// <summary>A connection as the platform may show it: never its URL, key or timeout. <see cref="Checks"/> is the
/// state of its last send, null until the first check was tried.</summary>
public sealed record ScreeningConnectionDto(
    string Name,
    string Adapter,
    string Country,
    string? CountryName,
    ScreeningChecksDto? Checks);

/// <summary>R23: the last send. The failure is a name of <c>ScreeningFailure</c>, never a message of the provider.</summary>
public sealed record ScreeningChecksDto(DateTimeOffset? LastSucceededAt, DateTimeOffset? LastFailedAt, string? LastFailure);

public class GetScreeningConnectionsQueryHandler(IApplicationDbContext db, IScreeningConnections connections)
    : IRequestHandler<GetScreeningConnectionsQuery, PagedList<ScreeningConnectionDto>>
{
    private const int DefaultPageSize = 20;

    public async Task<PagedList<ScreeningConnectionDto>> Handle(
        GetScreeningConnectionsQuery request,
        CancellationToken cancellationToken)
    {
        var names = connections.All.Select(connection => connection.Name).ToList();
        var states = await db.ScreeningConnectionStates.AsNoTracking()
            .Where(state => names.Contains(state.Connection))
            .ToDictionaryAsync(state => state.Connection, cancellationToken);
        var items = connections.All
            .OrderBy(connection => connection.Name, StringComparer.Ordinal)
            .Select(connection => new ScreeningConnectionDto(
                connection.Name,
                connection.Adapter,
                connection.Country,
                Domain.Instruments.Countries.NameOf(connection.Country),
                states.TryGetValue(connection.Name, out var state)
                    ? new ScreeningChecksDto(state.LastSucceededAt, state.LastFailedAt, state.LastFailure?.ToString())
                    : null))
            .ToList();
        return new PagedList<ScreeningConnectionDto>
        {
            Items = items,
            Page = 1,
            PageSize = Math.Max(DefaultPageSize, items.Count),
            TotalCount = items.Count
        };
    }
}
