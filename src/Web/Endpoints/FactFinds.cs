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

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerFactFind, "{customerId:guid}/fact-find").RequireAuthorization(Read);
    }

    [EndpointSummary("Get a customer's fact find")]
    [EndpointDescription("What the firm learned about the Customer for its advice, each part with the day the Customer said it, which parts are missing and the sums of the lines. A Customer with no fact find reads as an empty item.")]
    public static async Task<Ok<FactFindDto>> GetCustomerFactFind(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerFactFindQuery(customerId)));

    private static AuthorizationPolicy AnyOf(params string[] permissions) => new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(permissions))
        .Build();
}
