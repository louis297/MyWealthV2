using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Application.Users.ComplianceOfficers;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Compliance-role R5, R6: the people of the role ComplianceOfficer, for a SystemAdmin.</summary>
public class ComplianceOfficers : IEndpointGroup
{
    public static string RoutePrefix => "/users/compliance-officers";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetComplianceOfficers).RequireAuthorization(Policies.ComplianceOfficersManage);
        groupBuilder.MapGet(GetComplianceOfficer, "{id}").RequireAuthorization(Policies.ComplianceOfficersManage);
        groupBuilder.MapPost(CreateComplianceOfficer).RequireAuthorization(Policies.ComplianceOfficersManage);
        groupBuilder.MapPut(UpdateComplianceOfficer, "{id}").RequireAuthorization(Policies.ComplianceOfficersManage);
        groupBuilder.MapPost(DisableComplianceOfficer, "{id}/disable").RequireAuthorization(Policies.ComplianceOfficersManage);
        groupBuilder.MapPost(EnableComplianceOfficer, "{id}/enable").RequireAuthorization(Policies.ComplianceOfficersManage);
    }

    [EndpointSummary("List compliance officers")]
    [EndpointDescription("Returns a paged list of ComplianceOfficers. SystemAdmin only.")]
    public static async Task<Ok<PagedList<ComplianceOfficerDto>>> GetComplianceOfficers(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? tenantId = null,
        string? enabledOnly = null,
        string? search = null)
    {
        var result = await sender.Send(new GetComplianceOfficersQuery
        {
            Page = page,
            PageSize = pageSize,
            TenantId = tenantId,
            EnabledOnly = enabledOnly,
            Search = search
        });
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a compliance officer")]
    [EndpointDescription("Returns one ComplianceOfficer by PublicId. SystemAdmin only.")]
    public static async Task<Ok<ComplianceOfficerDto>> GetComplianceOfficer(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetComplianceOfficerByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Create a compliance officer")]
    [EndpointDescription("Creates a ComplianceOfficer with a password on an enabled tenant. SystemAdmin only.")]
    public static async Task<Created<CreatedComplianceOfficerDto>> CreateComplianceOfficer(
        ISender sender,
        CreateComplianceOfficerCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/users/compliance-officers/{id}", new CreatedComplianceOfficerDto(id));
    }

    [EndpointSummary("Update a compliance officer")]
    [EndpointDescription("Renames a ComplianceOfficer. Email, tenant, and role cannot change. SystemAdmin only.")]
    public static async Task<NoContent> UpdateComplianceOfficer(
        ISender sender,
        Guid id,
        UpdateComplianceOfficerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Disable a compliance officer")]
    [EndpointDescription("Disables a ComplianceOfficer. Idempotent. Not the last Active one of a tenant that reserves compliance. SystemAdmin only.")]
    public static async Task<NoContent> DisableComplianceOfficer(
        ISender sender,
        Guid id,
        DisableComplianceOfficerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Enable a compliance officer")]
    [EndpointDescription("Re-enables a ComplianceOfficer. Idempotent. SystemAdmin only.")]
    public static async Task<NoContent> EnableComplianceOfficer(
        ISender sender,
        Guid id,
        EnableComplianceOfficerCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
