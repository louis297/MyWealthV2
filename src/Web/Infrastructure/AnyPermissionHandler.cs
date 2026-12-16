using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using Microsoft.AspNetCore.Authorization;

namespace MyWealthV2.Web.Infrastructure;

public sealed class AnyPermissionHandler(ICurrentUser currentUser) : AuthorizationHandler<AnyPermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AnyPermissionRequirement requirement)
    {
        if (requirement.Policies.Any(currentUser.Holds))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
