using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Account-monitoring §8: <c>/suspicion-records</c>, every route with <c>suspicion-records.manage</c> (R1, R28).</summary>
public class SuspicionRecords : IEndpointGroup
{
    public static string RoutePrefix => "/suspicion-records";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetSuspicionRecords).RequireAuthorization(Policies.SuspicionRecordsManage);
        groupBuilder.MapGet(GetSuspicionRecord, "{id:guid}").RequireAuthorization(Policies.SuspicionRecordsManage);
        groupBuilder.MapPost(OpenSuspicionRecord).RequireAuthorization(Policies.SuspicionRecordsManage);
        groupBuilder.MapPost(DecideSuspicionRecord, "{id:guid}/decide").RequireAuthorization(Policies.SuspicionRecordsManage);
    }

    [EndpointSummary("List the suspicion records of the firm")]
    [EndpointDescription("The suspicion records of the caller's Tenant, the newest first; filters customerId and status.")]
    public static async Task<Ok<PagedList<SuspicionRecordDto>>> GetSuspicionRecords(
        ISender sender,
        Guid? customerId = null,
        string? status = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetSuspicionRecordsQuery(customerId, status, page, pageSize)));

    [EndpointSummary("Get a suspicion record")]
    [EndpointDescription("One suspicion record of the caller's Tenant, with the alerts it names and its decision.")]
    public static async Task<Ok<SuspicionRecordDto>> GetSuspicionRecord(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetSuspicionRecordByIdQuery(id)));

    [EndpointSummary("Open a suspicion record")]
    [EndpointDescription("Records that a person of the firm formed a suspicion about a Customer, on which day and on what grounds, and the alerts that led to it. It reports nothing to anyone.")]
    public static async Task<Created<CreatedIdDto>> OpenSuspicionRecord(ISender sender, OpenSuspicionRecordCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Decide a suspicion record")]
    [EndpointDescription("Records that the firm reported the suspicion, with the day and the reference it was given, or that it did not, with a note. A decided record does not change.")]
    public static async Task<NoContent> DecideSuspicionRecord(ISender sender, Guid id, DecideSuspicionRecordCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
