using System.Security.Claims;
using MediatR;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Infrastructure.Data.RichSeeding;

namespace MyWealthV2.Web.Services;

/// <summary>
/// Rich-demo-seed R24: runs a command as a person by giving its scope the principal a token of that person carries,
/// so <see cref="CurrentUser"/> and every policy see that person as they do on a request.
/// </summary>
public sealed class RichSeedActor(IServiceScopeFactory scopes, IHttpContextAccessor accessor) : IRichSeedActor
{
    private const string AuthenticationType = "RichSeed";

    public async Task<TResponse> SendAsync<TResponse>(
        Guid personPublicId, IRequest<TResponse> request, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var previous = accessor.HttpContext;
        accessor.HttpContext = await ContextAsync(scope.ServiceProvider, personPublicId, cancellationToken);
        try
        {
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, cancellationToken);
        }
        finally
        {
            accessor.HttpContext = previous;
        }
    }

    public async Task SendAsync(Guid personPublicId, IRequest request, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var previous = accessor.HttpContext;
        accessor.HttpContext = await ContextAsync(scope.ServiceProvider, personPublicId, cancellationToken);
        try
        {
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, cancellationToken);
        }
        finally
        {
            accessor.HttpContext = previous;
        }
    }

    private static async Task<HttpContext> ContextAsync(
        IServiceProvider services, Guid personPublicId, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<IApplicationDbContext>();
        var person = await db.Users.AsNoTracking().SingleAsync(row => row.PublicId == personPublicId, cancellationToken);
        var claims = new List<Claim> { new(AuthClaims.Subject, person.PublicId.ToString()) };
        if (person.TenantId is { } tenantId)
        {
            var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
            claims.Add(new Claim(AuthClaims.TenantId, tenant.PublicId.ToString()));
            claims.Add(new Claim(AuthClaims.TenantCode, tenant.Code));
        }

        return new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, AuthenticationType)),
            RequestServices = services
        };
    }
}
