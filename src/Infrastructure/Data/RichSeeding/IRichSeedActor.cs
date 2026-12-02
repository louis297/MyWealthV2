using MediatR;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R24: sends an application command as a named person, through the same pipeline (validation,
/// authorization, current user) as a request from that person. Each call runs in its own scope.
/// </summary>
public interface IRichSeedActor
{
    Task<TResponse> SendAsync<TResponse>(Guid personPublicId, IRequest<TResponse> request, CancellationToken cancellationToken);

    Task SendAsync(Guid personPublicId, IRequest request, CancellationToken cancellationToken);
}
