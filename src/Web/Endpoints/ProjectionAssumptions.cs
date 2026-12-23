using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Goal-projections §8: the projection assumptions of a Tenant, a sub-resource of <c>/tenants/{tenantId}</c>.</summary>
public class ProjectionAssumptions : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId:guid}/projection-assumptions";

    /// <summary>R1: everyone of the firm but a Customer, and a SystemAdmin.</summary>
    private static readonly AuthorizationPolicy Read = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.TenantsManage, Policies.AdviceRead))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetProjectionAssumptions).RequireAuthorization(Read);
        groupBuilder.MapGet(GetProjectionAssumptionsVersion, "versions/{number:int}").RequireAuthorization(Read);
        groupBuilder.MapPut(WriteProjectionAssumptions, string.Empty).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("Get the projection assumptions of a tenant")]
    [EndpointDescription("The current version: a return for a risk profile of the firm, inflation, the growth of what a customer adds and the return while a sum is spent, each a percentage a year. A tenant that has written none has the platform's starting values as version 1. A SystemAdmin reads any tenant; any other caller the own tenant only, and another id is a 404.")]
    public static async Task<Ok<ProjectionAssumptionsDto>> GetProjectionAssumptions(ISender sender, Guid tenantId) =>
        TypedResults.Ok(await sender.Send(new GetProjectionAssumptionsQuery(tenantId)));

    [EndpointSummary("Get a version of the projection assumptions of a tenant")]
    [EndpointDescription("One version by its number. A version never changes. A number that is not a version of the tenant is a 404.")]
    public static async Task<Ok<ProjectionAssumptionsDto>> GetProjectionAssumptionsVersion(
        ISender sender, Guid tenantId, int number) =>
        TypedResults.Ok(await sender.Send(new GetProjectionAssumptionsQuery(tenantId, number)));

    [EndpointSummary("Write the projection assumptions of a tenant")]
    [EndpointDescription("Takes the whole document and makes it a new version, the current one at once. replaces is the number of the current version as the caller read it; another number is a 409. No version that exists changes, and no projection of advice that was given. SystemAdmin only.")]
    public static async Task<NoContent> WriteProjectionAssumptions(
        ISender sender, Guid tenantId, WriteProjectionAssumptionsCommand command)
    {
        await sender.Send(command.For(tenantId));
        return TypedResults.NoContent();
    }
}
