using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-records §8: the advice records of a Customer, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class CustomerAdviceRecords : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers/{customerId:guid}/advice-records";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerAdviceRecords).RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPost(OpenAdviceRecord).RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetCustomerAdviceRecord, "{adviceRecordId:guid}").RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPut(SaveAdviceRecord, "{adviceRecordId:guid}").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(DiscardAdviceRecord, "{adviceRecordId:guid}/discard").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(GiveAdviceRecord, "{adviceRecordId:guid}/give").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(RecordAdviceDecision, "{adviceRecordId:guid}/decisions").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(MakeAdviceDocument, "{adviceRecordId:guid}/document").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(WithdrawAdviceRecord, "{adviceRecordId:guid}/withdraw").RequireAuthorization(Policies.AdviceManage);
    }

    [EndpointSummary("List the advice records of a customer")]
    [EndpointDescription("Those in preparation first, the one written last at the top, then the others by when they were given. Filters status, decision (an outcome or None), profileMatch and disclosure (Complete or Incomplete).")]
    public static async Task<Ok<PagedList<AdviceRecordLineDto>>> GetCustomerAdviceRecords(
        ISender sender,
        Guid customerId,
        string? status = null,
        string? decision = null,
        string? profileMatch = null,
        string? disclosure = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(
            new GetCustomerAdviceRecordsQuery(customerId, status, decision, profileMatch, disclosure, page, pageSize)));

    [EndpointSummary("Open an advice record of a customer")]
    [EndpointDescription("A record in preparation: a working paper, and not advice yet. Only the title is required. The platform recommends nothing: a person names every portfolio and writes every text.")]
    public static async Task<Created<CreatedIdDto>> OpenAdviceRecord(
        ISender sender, Guid customerId, OpenAdviceRecordCommand command)
    {
        var id = await sender.Send(command.For(customerId));
        return TypedResults.Created($"/users/customers/{customerId}/advice-records/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Get an advice record of a customer")]
    [EndpointDescription("While it is in preparation, what it rests on is that of the moment, and missing names what it still needs before it is given. Once it is given it reads as it was given. missing says what the platform asks for, not that the advice is good.")]
    public static async Task<Ok<AdviceRecordDto>> GetCustomerAdviceRecord(ISender sender, Guid customerId, Guid adviceRecordId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerAdviceRecordQuery(customerId, adviceRecordId)));

    [EndpointSummary("Save an advice record of a customer")]
    [EndpointDescription("Replaces the whole document of a record in preparation; what the body leaves out is cleared. A recommendation sent with its id stays the same recommendation. A save never asks for what the record still needs.")]
    public static async Task<NoContent> SaveAdviceRecord(
        ISender sender, Guid customerId, Guid adviceRecordId, SaveAdviceRecordCommand command)
    {
        await sender.Send(command.For(customerId, adviceRecordId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Discard an advice record of a customer")]
    [EndpointDescription("Removes a record in preparation with its recommendations. A record that was given is never removed.")]
    public static async Task<NoContent> DiscardAdviceRecord(
        ISender sender, Guid customerId, Guid adviceRecordId, DiscardAdviceRecordCommand command)
    {
        await sender.Send(command.For(customerId, adviceRecordId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Give an advice record of a customer")]
    [EndpointDescription("Says that the advice was given to the Customer on a day, and how. The record must need nothing more. It then keeps its content, the version of the fact find, the risk profile, the net worth and each portfolio as they are at this moment, and never changes again. No portfolio is assigned by it.")]
    public static async Task<NoContent> GiveAdviceRecord(
        ISender sender, Guid customerId, Guid adviceRecordId, GiveAdviceRecordCommand command)
    {
        await sender.Send(command.For(customerId, adviceRecordId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Record a customer's decision on an advice record")]
    [EndpointDescription("What the Customer decided about given advice, as a person of the firm heard it, and what that person did to check that the Customer understood. A line is added and never changed; the one recorded last is the decision. Nothing is assigned, opened or proposed by it.")]
    public static async Task<NoContent> RecordAdviceDecision(
        ISender sender, Guid customerId, Guid adviceRecordId, RecordAdviceDecisionCommand command)
    {
        await sender.Send(command.For(customerId, adviceRecordId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw an advice record of a customer")]
    [EndpointDescription("For a record that was given by mistake: under the wrong Customer, twice, or before it was finished. It stays on the file with who withdrew it, when and the note, and the Customer does not read it. Advice that the firm has changed its mind about is replaced by a later record instead.")]
    public static async Task<NoContent> WithdrawAdviceRecord(
        ISender sender, Guid customerId, Guid adviceRecordId, WithdrawAdviceRecordCommand command)
    {
        await sender.Send(command.For(customerId, adviceRecordId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Make the document of an advice record")]
    [EndpointDescription("Has the PDF of a given record made, when it has none: it was given before the firm had the report, or its document failed. Takes no field. Returns the id of the execution; the file is there once it succeeded. 400 for a record that is not given or was withdrawn, for one whose document exists or is being made, and in a firm the report is not granted to.")]
    public static async Task<IResult> MakeAdviceDocument(
        ISender sender, Guid customerId, Guid adviceRecordId, MakeAdviceDocumentCommand? command = null)
    {
        var id = await sender.Send((command ?? new MakeAdviceDocumentCommand()).For(customerId, adviceRecordId));
        return TypedResults.Accepted($"/reports/executions/{id}", new CreatedIdDto(id));
    }
}
