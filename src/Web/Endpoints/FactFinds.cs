using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FactFinds;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Fact-finds §8: the fact find of a Customer, a sub-resource of <c>/users/customers/{customerId}</c>.
/// Advice-records R2: a ComplianceOfficer reads and does not write.</summary>
public class FactFinds : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerFactFind, "{customerId:guid}/fact-find").RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPut(SaveCustomerFactFind, "{customerId:guid}/fact-find").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetCustomerFactFindVersion, "{customerId:guid}/fact-find/versions/{number:int}")
            .RequireAuthorization(Policies.AdviceRead);
    }

    [EndpointSummary("Get a version of a customer's fact find")]
    [EndpointDescription("One version by its number, with its own missing parts and sums. Without the net worth, which is on the advice record that rests on the version, and without a row version. A number that is not a version of the fact find is a 404.")]
    public static async Task<Ok<FactFindVersionDto>> GetCustomerFactFindVersion(ISender sender, Guid customerId, int number) =>
        TypedResults.Ok(await sender.Send(new GetCustomerFactFindVersionQuery(customerId, number)));

    [EndpointSummary("Get a customer's fact find")]
    [EndpointDescription("What the firm learned about the Customer for its advice, each part with the day the Customer said it, which parts are missing and the sums of the lines. A Customer with no fact find reads as an empty item.")]
    public static async Task<Ok<FactFindDto>> GetCustomerFactFind(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerFactFindQuery(customerId)));

    [EndpointSummary("Save a customer's fact find")]
    [EndpointDescription("Replaces the four parts as one document; a part left out is cleared. The first write creates the fact find and sends rowVersion null, a later one sends the rowVersion of the read.")]
    public static async Task<NoContent> SaveCustomerFactFind(ISender sender, Guid customerId, SaveCustomerFactFindCommand command)
    {
        command.Path = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
