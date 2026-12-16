using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users.RelationshipEnds;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-file-and-register §8: the ends of the business relationship of a Customer, a sub-resource of
/// <c>/users/customers/{customerId}</c>, for a holder of <c>customers.manage</c>.</summary>
public class RelationshipEnds : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    // Compliance-role R10: the read also takes due-diligence.manage; the two writes do not.
    private static readonly AuthorizationPolicy Read = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.DueDiligenceManage))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(StateRelationshipEnd, "{customerId:guid}/relationship-ends")
            .RequireAuthorization(Policies.CustomersManage);
        groupBuilder.MapPost(WithdrawRelationshipEnd, "{customerId:guid}/relationship-ends/{id:guid}/withdraw")
            .RequireAuthorization(Policies.CustomersManage);
        groupBuilder.MapGet(GetRelationshipEnds, "{customerId:guid}/relationship-ends")
            .RequireAuthorization(Read);
    }

    [EndpointSummary("State the end of the business relationship of a customer")]
    [EndpointDescription("Records the day the Customer stopped being a customer of the firm, with a note, once every account of the Customer is closed. While it is in force no account is opened or reopened for the Customer, and the Customer has a keep-until day.")]
    public static async Task<Created<CreatedIdDto>> StateRelationshipEnd(
        ISender sender, Guid customerId, StateRelationshipEndCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/relationship-ends", new CreatedIdDto(id));
    }

    [EndpointSummary("Withdraw the end of the business relationship of a customer")]
    [EndpointDescription("Withdraws an end in force, with a note: to correct a wrong day, or when the Customer comes back. A withdrawn end counts for nothing.")]
    public static async Task<NoContent> WithdrawRelationshipEnd(
        ISender sender, Guid customerId, Guid id, WithdrawRelationshipEndCommand command)
    {
        command.CustomerId = customerId;
        command.EndId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the ends of the business relationship of a customer")]
    [EndpointDescription("Newest first, with their notes and withdrawals. For a holder of customers.manage only.")]
    public static async Task<Ok<PagedList<RelationshipEndDto>>> GetRelationshipEnds(
        ISender sender, Guid customerId, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetRelationshipEndsQuery(customerId, page, pageSize)));
}
