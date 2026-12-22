using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FactFinds;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Fact-finds §8: the fact find of a Customer, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class FactFinds : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers";

    /// <summary>R1: a ComplianceOfficer reads and does not write.</summary>
    private static readonly AuthorizationPolicy Read =
        AnyOf(Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage);

    /// <summary>R1, R2: the Customer's Adviser or a TenantAdmin.</summary>
    private static readonly AuthorizationPolicy Write = AnyOf(Policies.CustomersManage, Policies.CustomersManageOwn);

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerFactFind, "{customerId:guid}/fact-find").RequireAuthorization(Read);
        groupBuilder.MapPut(SaveCustomerFactFind, "{customerId:guid}/fact-find").RequireAuthorization(Write);
    }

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

    private static AuthorizationPolicy AnyOf(params string[] permissions) => new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(permissions))
        .Build();
}
