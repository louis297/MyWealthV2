using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-screening §8: the screenings and the hits of the parties of the due diligence record of
/// <c>/users/customers/{customerId}</c>. Every route takes <c>due-diligence.screen</c> (R1).</summary>
public class DueDiligenceScreenings : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private const string Base = "{customerId:guid}/due-diligence";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerScreening, $"{Base}/screening").RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapGet(GetCustomerScreenings, $"{Base}/screenings").RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapPost(RecordOwnSearch, $"{Base}/parties/{{partyId:guid}}/screenings")
            .RequireAuthorization(Policies.DueDiligenceScreen);
    }

    [EndpointSummary("Get the screening of a customer's due diligence record")]
    [EndpointDescription("The Tenant's provider and settings, and for each party whether it is screened, the screening that covers it, the one that waits, and its hits with their actions. TenantAdmin only.")]
    public static async Task<Ok<ScreeningReadDto>> GetCustomerScreening(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerScreeningQuery(customerId)));

    [EndpointSummary("List the screenings of a customer's due diligence record")]
    [EndpointDescription("Every screening of the record's parties, newest first, with what each answer carried. TenantAdmin only.")]
    public static async Task<Ok<PagedList<ScreeningItemDto>>> GetCustomerScreenings(
        ISender sender,
        Guid customerId,
        int page = 1,
        int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetCustomerScreeningsQuery(customerId, page, pageSize)));

    [EndpointSummary("Record an own search")]
    [EndpointDescription("Records that a person of the firm searched for the party themselves: what was searched, on which day, and what was found, each entry as a hit to decide. TenantAdmin only.")]
    public static async Task<Created<CreatedIdDto>> RecordOwnSearch(
        ISender sender,
        Guid customerId,
        Guid partyId,
        RecordOwnSearchCommand command)
    {
        command.CustomerId = customerId;
        command.PartyId = partyId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/screenings", new CreatedIdDto(id));
    }
}
