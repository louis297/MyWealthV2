using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Disclosure;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Advice-disclosure §8: what a Customer was given, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class CustomerDisclosures : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers/{customerId:guid}/disclosures";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(RecordDisclosureLine).RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetCustomerDisclosureLine, "{disclosureId:guid}").RequireAuthorization(Policies.AdviceRead);
    }

    [EndpointSummary("Record that a customer was given disclosure")]
    [EndpointDescription("The day, how, whether in writing, and what: some sections of one version of the firm's disclosure statement, the statement of one adviser, or both. The platform sends nothing. A line never changes; a wrong one is withdrawn. A TenantAdmin of the tenant or the customer's Adviser.")]
    public static async Task<Created<CreatedIdDto>> RecordDisclosureLine(
        ISender sender, Guid customerId, RecordDisclosureLineCommand command)
    {
        var id = await sender.Send(command.For(customerId));
        return TypedResults.Created($"/users/customers/{customerId}/disclosures/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Get a disclosure line of a customer")]
    [EndpointDescription("What the customer was given on one day, in the words of the versions the line names, with the advisory fee schedules of that day when it names the section Fees. A line that is not of the customer is a 404.")]
    public static async Task<Ok<DisclosureLineDto>> GetCustomerDisclosureLine(ISender sender, Guid customerId, Guid disclosureId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerDisclosureLineQuery(customerId, disclosureId)));
}
