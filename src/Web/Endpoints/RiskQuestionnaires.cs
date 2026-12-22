using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Risk-profiles §8: the risk questionnaire of a Tenant, a sub-resource of <c>/tenants/{tenantId}</c>.</summary>
public class RiskQuestionnaires : IEndpointGroup
{
    public static string RoutePrefix => "/tenants/{tenantId:guid}/risk-questionnaire";

    /// <summary>R1: everyone of the firm but a Customer, and a SystemAdmin.</summary>
    private static readonly AuthorizationPolicy Read = AnyOf(
        Policies.TenantsManage, Policies.CustomersManage, Policies.CustomersManageOwn, Policies.DueDiligenceManage);

    /// <summary>R1: a ComplianceOfficer reads the questionnaire and does not try answers.</summary>
    private static readonly AuthorizationPolicy Preview =
        AnyOf(Policies.TenantsManage, Policies.CustomersManage, Policies.CustomersManageOwn);

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetRiskQuestionnaire).RequireAuthorization(Read);
        groupBuilder.MapGet(GetRiskQuestionnaireVersion, "versions/{number:int}").RequireAuthorization(Read);
        groupBuilder.MapPut(WriteRiskQuestionnaire, string.Empty).RequireAuthorization(Policies.TenantsManage);
        groupBuilder.MapPost(PreviewRiskOutcome, "preview").RequireAuthorization(Preview);
    }

    [EndpointSummary("Get the risk questionnaire of a tenant")]
    [EndpointDescription("The current version: the firm's list of risk profiles from the least risk to the most, and its questions with what each answer counts for. A tenant that has written none has the platform's starting example as version 1. A SystemAdmin reads any tenant; any other caller the own tenant only, and another id is a 404.")]
    public static async Task<Ok<RiskQuestionnaireDto>> GetRiskQuestionnaire(ISender sender, Guid tenantId) =>
        TypedResults.Ok(await sender.Send(new GetRiskQuestionnaireQuery(tenantId)));

    [EndpointSummary("Get a version of the risk questionnaire of a tenant")]
    [EndpointDescription("One version by its number. A version never changes. A number that is not a version of the tenant is a 404.")]
    public static async Task<Ok<RiskQuestionnaireDto>> GetRiskQuestionnaireVersion(ISender sender, Guid tenantId, int number) =>
        TypedResults.Ok(await sender.Send(new GetRiskQuestionnaireQuery(tenantId, number)));

    [EndpointSummary("Write the risk questionnaire of a tenant")]
    [EndpointDescription("Takes the whole document and makes it a new version, the current one at once. replaces is the number of the current version as the caller read it; another number is a 409. No version and no assessment that exists changes. SystemAdmin only.")]
    public static async Task<NoContent> WriteRiskQuestionnaire(ISender sender, Guid tenantId, WriteRiskQuestionnaireCommand command)
    {
        await sender.Send(command.For(tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Preview what a set of answers gives")]
    [EndpointDescription("The score, the profile the firm's own table gives for it, the ceiling and the worked-out profile, for one answer to each question of the current version. Stores nothing.")]
    public static async Task<Ok<RiskOutcomeDto>> PreviewRiskOutcome(ISender sender, Guid tenantId, PreviewRiskOutcomeQuery query) =>
        TypedResults.Ok(await sender.Send(query.For(tenantId)));

    private static AuthorizationPolicy AnyOf(params string[] permissions) => new AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .AddRequirements(new AnyPermissionRequirement(permissions))
        .Build();
}
