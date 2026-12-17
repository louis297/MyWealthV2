using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence.Reliance;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-reliance §8: the reliance arrangements of the caller's Tenant. A holder of
/// <c>reliance-arrangements.manage</c> writes them; everyone who prepares a due diligence record reads them.</summary>
public class RelianceArrangements : IEndpointGroup
{
    public static string RoutePrefix => "/reliance-arrangements";

    // R1: the two reads take the permission or one of the three names that prepare a record.
    private static readonly AuthorizationPolicy Read = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(
            Policies.RelianceArrangementsManage, Policies.CustomersManage, Policies.CustomersManageOwn,
            Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetRelianceArrangements).RequireAuthorization(Read);
        groupBuilder.MapGet(GetRelianceArrangement, "{id:guid}").RequireAuthorization(Read);
        groupBuilder.MapPost(CreateRelianceArrangement).RequireAuthorization(Policies.RelianceArrangementsManage);
        groupBuilder.MapPut(ChangeRelianceArrangement, "{id:guid}").RequireAuthorization(Policies.RelianceArrangementsManage);
        groupBuilder.MapPost(EndRelianceArrangement, "{id:guid}/end").RequireAuthorization(Policies.RelianceArrangementsManage);
    }

    [EndpointSummary("List the reliance arrangements of the firm")]
    [EndpointDescription("The arrangements of the caller's Tenant under which customer due diligence is done by someone else, in the order of the firm name. Filters: direction, status, basis (comma-separated) and a part of the firm name.")]
    public static async Task<Ok<PagedList<RelianceArrangementDto>>> GetRelianceArrangements(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? direction = null,
        string? status = null,
        string? basis = null,
        string? search = null) =>
        TypedResults.Ok(await sender.Send(new GetRelianceArrangementsQuery
        {
            Page = page,
            PageSize = pageSize,
            Direction = direction,
            Status = status,
            Basis = basis,
            Search = search
        }));

    [EndpointSummary("Get a reliance arrangement")]
    [EndpointDescription("One arrangement of the caller's Tenant, with how many verifications in force name it, how many of those await verification records, and how many reliance files were made for it.")]
    public static async Task<Ok<RelianceArrangementDto>> GetRelianceArrangement(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetRelianceArrangementQuery(id)));

    [EndpointSummary("Create a reliance arrangement")]
    [EndpointDescription("Records the firm's arrangement with one other firm under which customer due diligence is done by someone else: the direction, the basis, the other firm, the day the two agreed and a note. The platform checks nothing about the other firm.")]
    public static async Task<Created<CreatedIdDto>> CreateRelianceArrangement(
        ISender sender, CreateRelianceArrangementCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Change a reliance arrangement")]
    [EndpointDescription("Replaces the firm name, the country, the registration, the day agreed and the note of an arrangement in force. The direction and the basis do not change.")]
    public static async Task<NoContent> ChangeRelianceArrangement(
        ISender sender, Guid id, ChangeRelianceArrangementCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("End a reliance arrangement")]
    [EndpointDescription("Ends an arrangement in force on a day, with a note. No new verification names it and no new reliance file is made for it; what was written before stays. An end is not undone.")]
    public static async Task<NoContent> EndRelianceArrangement(
        ISender sender, Guid id, EndRelianceArrangementCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
