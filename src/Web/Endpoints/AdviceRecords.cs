using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-records §8: <c>/advice-records</c>, the list of the firm. One record is read under its Customer.</summary>
public class AdviceRecords : IEndpointGroup
{
    public static string RoutePrefix => "/advice-records";

    public static void Map(RouteGroupBuilder groupBuilder) =>
        groupBuilder.MapGet(GetAdviceRecords).RequireAuthorization(Policies.AdviceRead);

    [EndpointSummary("List the advice records of the firm")]
    [EndpointDescription("The records of the Customers the caller sees: those in preparation first, the one written last at the top, then the others by when they were given. Filters status, decision (an outcome or None), profileMatch, disclosure (Complete or Incomplete) and customerId.")]
    public static async Task<Ok<PagedList<AdviceRecordLineDto>>> GetAdviceRecords(
        ISender sender,
        string? status = null,
        string? decision = null,
        string? profileMatch = null,
        string? disclosure = null,
        Guid? customerId = null,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(
            new GetAdviceRecordsQuery(status, decision, profileMatch, disclosure, customerId, page, pageSize)));
}
