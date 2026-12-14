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
        groupBuilder.MapPost(RequestPartyScreening, $"{Base}/parties/{{partyId:guid}}/screenings/request")
            .RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapPost(MatchScreeningHit, $"{Base}/hits/{{hitId:guid}}/match").RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapPost(DismissScreeningHit, $"{Base}/hits/{{hitId:guid}}/dismiss").RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapPost(ConfirmScreeningHit, $"{Base}/hits/{{hitId:guid}}/confirm").RequireAuthorization(Policies.DueDiligenceScreen);
        groupBuilder.MapPost(ReopenScreeningHit, $"{Base}/hits/{{hitId:guid}}/reopen").RequireAuthorization(Policies.DueDiligenceScreen);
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

    [EndpointSummary("Ask for a screening of a party")]
    [EndpointDescription("Asks the Tenant's screening provider for a new screening of the party's name and date of birth in the current submission; the worker sends it. TenantAdmin only.")]
    public static async Task<Created<CreatedIdDto>> RequestPartyScreening(
        ISender sender,
        Guid customerId,
        Guid partyId,
        RequestPartyScreeningCommand command)
    {
        command.CustomerId = customerId;
        command.PartyId = partyId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/due-diligence/screenings", new CreatedIdDto(id));
    }

    [EndpointSummary("Mark a screening hit as a match")]
    [EndpointDescription("One person says that the entry of the list is the party, with a note. A match on a sanctions list also takes customers.restrict and sets a restriction on the Customer. TenantAdmin only.")]
    public static Task<NoContent> MatchScreeningHit(ISender sender, Guid customerId, Guid hitId, MatchScreeningHitCommand command) =>
        ActAsync(sender, customerId, hitId, command);

    [EndpointSummary("Propose that a screening hit is not a match")]
    [EndpointDescription("One person proposes that the entry of the list is not the party, with a note; a second person confirms it. TenantAdmin only.")]
    public static Task<NoContent> DismissScreeningHit(ISender sender, Guid customerId, Guid hitId, DismissScreeningHitCommand command) =>
        ActAsync(sender, customerId, hitId, command);

    [EndpointSummary("Confirm that a screening hit is not a match")]
    [EndpointDescription("A second person confirms a colleague's proposal that the entry is not the party; the person who proposed it cannot. TenantAdmin only.")]
    public static Task<NoContent> ConfirmScreeningHit(ISender sender, Guid customerId, Guid hitId, ConfirmScreeningHitCommand command) =>
        ActAsync(sender, customerId, hitId, command);

    [EndpointSummary("Reopen a screening hit")]
    [EndpointDescription("Makes a hit Open again, with a note; it holds an approval again. A reopening lifts no restriction. TenantAdmin only.")]
    public static Task<NoContent> ReopenScreeningHit(ISender sender, Guid customerId, Guid hitId, ReopenScreeningHitCommand command) =>
        ActAsync(sender, customerId, hitId, command);

    private static async Task<NoContent> ActAsync(ISender sender, Guid customerId, Guid hitId, ScreeningHitActionCommand command)
    {
        command.CustomerId = customerId;
        command.HitId = hitId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
