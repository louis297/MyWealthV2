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
        groupBuilder.MapGet(GetCustomerDisclosures).RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPost(RecordDisclosureLine).RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetCustomerDisclosureLine, "{disclosureId:guid}").RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPost(AcknowledgeDisclosureLine, "{disclosureId:guid}/acknowledgement")
            .RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(WithdrawDisclosureLine, "{disclosureId:guid}/withdraw").RequireAuthorization(Policies.AdviceManage);
    }

    [EndpointSummary("Get what a customer was given of the firm's disclosure")]
    [EndpointDescription("Worked out at the read from the versions of the firm's statement, the statement of the customer's adviser and the lines in force: each section reads NotGiven, Given or Changed, and each of the two stages Complete or Incomplete. Complete says that lines name every part at a version that counts, not that the disclosure meets the law. With every line, withdrawn ones too.")]
    public static async Task<Ok<CustomerDisclosuresDto>> GetCustomerDisclosures(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerDisclosuresQuery(customerId)));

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

    [EndpointSummary("Record that a customer acknowledged a disclosure")]
    [EndpointDescription("That the customer said they received what the line names, as a person of the firm heard or read it: the day, the channel and a note. Set once and never changed. No rule of the platform asks for it. A TenantAdmin of the tenant or the customer's Adviser.")]
    public static async Task<NoContent> AcknowledgeDisclosureLine(
        ISender sender, Guid customerId, Guid disclosureId, AcknowledgeDisclosureLineCommand command)
    {
        await sender.Send(command.For(customerId, disclosureId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw a disclosure line")]
    [EndpointDescription("For a line that was recorded by mistake, with a note that says why. The line is kept, counts for nothing from then on, and the customer does not read it. A withdrawal is not taken back. A TenantAdmin of the tenant or the customer's Adviser.")]
    public static async Task<NoContent> WithdrawDisclosureLine(
        ISender sender, Guid customerId, Guid disclosureId, WithdrawDisclosureLineCommand command)
    {
        await sender.Send(command.For(customerId, disclosureId));
        return TypedResults.NoContent();
    }
}
