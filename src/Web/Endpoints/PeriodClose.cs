using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.PeriodClose;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The close date changes of the caller's Tenant (docs/features/period-close.md §8). <c>{id}</c> takes a GUID
/// only.</summary>
public class PeriodClose : IEndpointGroup
{
    public static string RoutePrefix => "/period-close/changes";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCloseDateChanges).RequireAuthorization(Policies.PeriodCloseManage);
        groupBuilder.MapGet(GetCloseDateChange, "{id:guid}").RequireAuthorization(Policies.PeriodCloseManage);
        groupBuilder.MapPost(ChangeCloseDate).RequireAuthorization(Policies.PeriodCloseManage);
    }

    [EndpointSummary("List close date changes")]
    [EndpointDescription("The changes of the caller's Tenant's close date, newest first (R30).")]
    public static async Task<Ok<PagedList<CloseDateChangeDto>>> GetCloseDateChanges(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetCloseDateChangesQuery(page, pageSize, tenantId)));

    [EndpointSummary("Get a close date change")]
    [EndpointDescription("One change of the caller's Tenant's close date (R30).")]
    public static async Task<Ok<CloseDateChangeDto>> GetCloseDateChange(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetCloseDateChangeByIdQuery(id)));

    [EndpointSummary("Change the close date")]
    [EndpointDescription("Closes the books of the caller's Tenant through a date, or moves the date back with a note (R8). The date is at most the last final day.")]
    public static async Task<Created<CreatedIdDto>> ChangeCloseDate(ISender sender, ChangeCloseDateCommand command)
    {
        var created = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{created.Id}", created);
    }
}
