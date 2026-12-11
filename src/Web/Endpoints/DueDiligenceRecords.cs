using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Due-diligence-records §8: the due diligence record, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class DueDiligenceRecords : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    private static readonly AuthorizationPolicy ManageOrOwn = new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(Policies.CustomersManage, Policies.CustomersManageOwn))
        .Build();

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerDueDiligence, "{customerId:guid}/due-diligence").RequireAuthorization(ManageOrOwn);
        groupBuilder.MapPut(SaveCustomerDueDiligence, "{customerId:guid}/due-diligence").RequireAuthorization(ManageOrOwn);
    }

    [EndpointSummary("Get a customer's due diligence record")]
    [EndpointDescription("Who the Customer is and why they are with the firm, and what the record still lacks. A Customer with no record reads as an empty item.")]
    public static async Task<Ok<DueDiligenceDto>> GetCustomerDueDiligence(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerDueDiligenceQuery(customerId)));

    [EndpointSummary("Save a customer's due diligence record")]
    [EndpointDescription("Replaces the whole document: the kind of holder, the Customer party's particulars and the relationship. A field left out is cleared. rowVersion is the one the read returned, null for the first write.")]
    public static async Task<NoContent> SaveCustomerDueDiligence(ISender sender, Guid customerId, SaveCustomerDueDiligenceCommand command)
    {
        command.Path = customerId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
