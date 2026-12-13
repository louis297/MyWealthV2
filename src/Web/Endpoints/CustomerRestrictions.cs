using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users.Restrictions;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-decision §8: the restrictions of a Customer, a sub-resource of
/// <c>/users/customers/{customerId}</c>, for a holder of <c>customers.restrict</c>.</summary>
public class CustomerRestrictions : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(RestrictCustomer, "{customerId:guid}/restrictions").RequireAuthorization(Policies.CustomersRestrict);
        groupBuilder.MapPost(LiftCustomerRestriction, "{customerId:guid}/restrictions/{id:guid}/lift")
            .RequireAuthorization(Policies.CustomersRestrict);
        groupBuilder.MapGet(GetCustomerRestrictions, "{customerId:guid}/restrictions").RequireAuthorization(Policies.CustomersRestrict);
    }

    [EndpointSummary("Restrict a customer")]
    [EndpointDescription("Sets a restriction with a reason. While it is in force, nothing comes in for the Customer: no new Custodial account, receipt, buy order, rebalance or transfer in. The way out stays open.")]
    public static async Task<Created<CreatedIdDto>> RestrictCustomer(ISender sender, Guid customerId, RestrictCustomerCommand command)
    {
        command.CustomerId = customerId;
        var id = await sender.Send(command);
        return TypedResults.Created($"{RoutePrefix}/{customerId}/restrictions", new CreatedIdDto(id));
    }

    [EndpointSummary("Lift a restriction of a customer")]
    [EndpointDescription("Lifts a restriction in force, with a note. Nothing that was refused while it was in force is replayed.")]
    public static async Task<NoContent> LiftCustomerRestriction(
        ISender sender, Guid customerId, Guid id, LiftCustomerRestrictionCommand command)
    {
        command.CustomerId = customerId;
        command.RestrictionId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the restrictions of a customer")]
    [EndpointDescription("Newest first, with their reasons and lifts. For a holder of customers.restrict only.")]
    public static async Task<Ok<PagedList<CustomerRestrictionDto>>> GetCustomerRestrictions(
        ISender sender, Guid customerId, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetCustomerRestrictionsQuery(customerId, page, pageSize)));
}
