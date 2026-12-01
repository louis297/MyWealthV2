using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.AdvisorySchedules;
using MyWealthV2.Application.Fees.AdvisorySchedules.Commands;
using MyWealthV2.Application.Fees.AdvisorySchedules.Queries;

namespace MyWealthV2.Web.Endpoints;

/// <summary>
/// Advisory fee schedules under the <c>/fees</c> namespace prefix (advisory-fee-accrual §8). <c>{id}</c> takes a GUID
/// only, so <c>preview</c> is never read as an id.
/// </summary>
public class AdvisoryFeeSchedules : IEndpointGroup
{
    public static string RoutePrefix => "/fees/advisory-schedules";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAdvisoryFeeSchedules).RequireAuthorization(Policies.FeesRead);
        groupBuilder.MapGet(GetAdvisoryFeeSchedule, "{id:guid}").RequireAuthorization(Policies.FeesRead);
        groupBuilder.MapPost(CreateAdvisoryFeeSchedule).RequireAuthorization(Policies.FeesManage);
        groupBuilder.MapPost(PreviewAdvisoryFee, "preview").RequireAuthorization(Policies.FeesRead);
        groupBuilder.MapPut(UpdateAdvisoryFeeSchedule, "{id:guid}").RequireAuthorization(Policies.FeesManage);
        groupBuilder.MapDelete(DeleteAdvisoryFeeSchedule, "{id:guid}").RequireAuthorization(Policies.FeesManage);
    }

    [EndpointSummary("List advisory fee schedules")]
    [EndpointDescription("Returns a paged list of the advisory fee schedules of one tenant, by currency then first day.")]
    public static async Task<Ok<PagedList<AdvisoryFeeScheduleDto>>> GetAdvisoryFeeSchedules(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? currency = null,
        Guid? tenantId = null)
    {
        var result = await sender.Send(new GetAdvisoryFeeSchedulesQuery(page, pageSize, currency, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get an advisory fee schedule")]
    [EndpointDescription("Returns one advisory fee schedule by PublicId, with whether it is in effect.")]
    public static async Task<Ok<AdvisoryFeeScheduleDto>> GetAdvisoryFeeSchedule(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetAdvisoryFeeScheduleByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Create an advisory fee schedule")]
    [EndpointDescription("Adds a schedule row for one Account currency from a day after today.")]
    public static async Task<Created<CreatedAdvisoryFeeScheduleDto>> CreateAdvisoryFeeSchedule(
        ISender sender,
        CreateAdvisoryFeeScheduleCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/fees/advisory-schedules/{id}", new CreatedAdvisoryFeeScheduleDto(id));
    }

    [EndpointSummary("Preview an advisory fee")]
    [EndpointDescription("Works out what bands that are not saved charge on up to 5 account values: the fee of a year and of one day. Writes nothing; not a quote for any account.")]
    public static async Task<Ok<AdvisoryFeePreviewDto>> PreviewAdvisoryFee(ISender sender, PreviewAdvisoryFeeQuery query)
    {
        var preview = await sender.Send(query);
        return TypedResults.Ok(preview);
    }

    [EndpointSummary("Update an advisory fee schedule")]
    [EndpointDescription("Replaces a pending schedule row. A row in effect cannot change. The currency cannot change.")]
    public static async Task<NoContent> UpdateAdvisoryFeeSchedule(
        ISender sender,
        Guid id,
        UpdateAdvisoryFeeScheduleCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete an advisory fee schedule")]
    [EndpointDescription("Deletes a pending schedule row. A row in effect cannot be deleted.")]
    public static async Task<NoContent> DeleteAdvisoryFeeSchedule(ISender sender, Guid id)
    {
        await sender.Send(new DeleteAdvisoryFeeScheduleCommand(id));
        return TypedResults.NoContent();
    }
}
