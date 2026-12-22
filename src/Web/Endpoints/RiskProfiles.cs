using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Risk-profiles §8: the risk profile of a Customer, a sub-resource of <c>/users/customers/{customerId}</c>.</summary>
public class RiskProfiles : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers/{customerId:guid}/risk-profile";

    /// <summary>R2, R3: the Customer's Adviser or a TenantAdmin.</summary>
    private static readonly AuthorizationPolicy Write = AnyOf(Policies.CustomersManage, Policies.CustomersManageOwn);

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(RecordRiskProfileAssessment, "assessments").RequireAuthorization(Write);
    }

    [EndpointSummary("Record a risk profile assessment of a customer")]
    [EndpointDescription("One answer to each question of the firm's current questionnaire, with the day the Customer gave them. A null profile sets the one the answers give; another one needs a reason. An assessment is never changed: a change is a new one.")]
    public static async Task<Created<CreatedIdDto>> RecordRiskProfileAssessment(
        ISender sender, Guid customerId, RecordRiskProfileAssessmentCommand command)
    {
        var id = await sender.Send(command.For(customerId));
        return TypedResults.Created(
            $"/users/customers/{customerId}/risk-profile/assessments/{id}", new CreatedIdDto(id));
    }

    private static AuthorizationPolicy AnyOf(params string[] permissions) => new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(permissions))
        .Build();
}
