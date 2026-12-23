using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Disclosure;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-disclosure §8: the disclosure statement of a Tenant, a sub-resource of <c>/tenants/{tenantId}</c>.</summary>
public class DisclosureStatements : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId:guid}/disclosure-statement";

    /// <summary>R1: everyone of the firm but a Customer, and a SystemAdmin.</summary>
    private static readonly AuthorizationPolicy Read = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement([Policies.TenantsManage, Policies.AdviceRead]))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetDisclosureStatement).RequireAuthorization(Read);
        groupBuilder.MapGet(GetDisclosureStatementVersion, "versions/{number:int}").RequireAuthorization(Read);
        groupBuilder.MapPut(WriteDisclosureStatement, string.Empty).RequireAuthorization(Policies.TenantsManage);
    }

    [EndpointSummary("Get the disclosure statement of a tenant")]
    [EndpointDescription("The current version of the firm's own texts about itself and its advice, one for each of seven sections, with the advisory fee schedules that apply today and the list of versions. A tenant that has written none reads version 0 with no text. A SystemAdmin reads any tenant; any other caller the own tenant only, and another id is a 404.")]
    public static async Task<Ok<DisclosureStatementDto>> GetDisclosureStatement(ISender sender, Guid tenantId) =>
        TypedResults.Ok(await sender.Send(new GetDisclosureStatementQuery(tenantId)));

    [EndpointSummary("Get a version of the disclosure statement of a tenant")]
    [EndpointDescription("One version by its number. A version never changes. A number that is not a version of the tenant, 0 among them, is a 404.")]
    public static async Task<Ok<DisclosureStatementVersionDto>> GetDisclosureStatementVersion(ISender sender, Guid tenantId, int number) =>
        TypedResults.Ok(await sender.Send(new GetDisclosureStatementVersionQuery(tenantId, number)));

    [EndpointSummary("Write the disclosure statement of a tenant")]
    [EndpointDescription("Takes the whole document and makes it a new version, the current one at once. replaces is the number of the current version as the caller read it, 0 while none was written; another number is a 409. materialChanges names the sections that this version changes materially, as the person who writes it says. SystemAdmin only.")]
    public static async Task<NoContent> WriteDisclosureStatement(
        ISender sender, Guid tenantId, WriteDisclosureStatementCommand command)
    {
        await sender.Send(command.For(tenantId));
        return TypedResults.NoContent();
    }
}
