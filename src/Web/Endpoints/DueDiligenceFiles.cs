using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.DueDiligence.Reliance;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-file-and-register §8: the due diligence file of a Customer and the records of the files made,
/// for a holder of <c>due-diligence.file</c>.</summary>
public class DueDiligenceFiles : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(MakeDueDiligenceFile, "{customerId:guid}/due-diligence/file")
            .RequireAuthorization(Policies.DueDiligenceFile);
        groupBuilder.MapGet(GetDueDiligenceFileExports, "{customerId:guid}/due-diligence/file/exports")
            .RequireAuthorization(Policies.DueDiligenceFile);
        groupBuilder.MapPost(MakeRelianceFile, "{customerId:guid}/due-diligence/reliance-file")
            .RequireAuthorization(Policies.DueDiligenceFile);
    }

    [EndpointSummary("Make the due diligence file of a customer")]
    [EndpointDescription("One PDF of everything the firm holds about the Customer for due diligence, or an archive with the PDF and the copies of the documents. Made in the request and not stored; that it was made is recorded with the reason.")]
    public static async Task<IResult> MakeDueDiligenceFile(
        ISender sender, HttpResponse response, Guid customerId, MakeDueDiligenceFileCommand command)
    {
        command.CustomerId = customerId;
        var file = await sender.Send(command);
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.FileName);
    }

    [EndpointSummary("List the due diligence files made of a customer")]
    [EndpointDescription("Who made each file, when, for what reason and with how many copies, the newest first.")]
    public static async Task<Ok<PagedList<DueDiligenceFileExportDto>>> GetDueDiligenceFileExports(
        ISender sender, Guid customerId, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetDueDiligenceFileExportsQuery(customerId, page, pageSize)));

    [EndpointSummary("Make the reliance file of a customer")]
    [EndpointDescription("For a firm that relies on this firm: one PDF of the identity information of the approved due diligence record and how each part of it was verified, or an archive with the PDF and the copies of the documents. It holds nothing the firm decided about the Customer beyond the approval and its level. Made in the request and not stored; that it was made is recorded with the reason and the other firm.")]
    public static async Task<IResult> MakeRelianceFile(
        ISender sender, HttpResponse response, Guid customerId, MakeRelianceFileCommand command)
    {
        command.CustomerId = customerId;
        var file = await sender.Send(command);
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.FileName);
    }
}
