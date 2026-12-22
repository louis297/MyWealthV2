using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.RiskProfiles;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Risk-profiles §8: the risk profile of a Customer, a sub-resource of <c>/users/customers/{customerId}</c>.
/// Advice-records R2: a ComplianceOfficer reads and does not write.</summary>
public class RiskProfiles : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers/{customerId:guid}/risk-profile";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetCustomerRiskProfile).RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapGet(GetCustomerRiskProfileAssessment, "assessments/{assessmentId:guid}").RequireAuthorization(Policies.AdviceRead);
        groupBuilder.MapPost(RecordRiskProfileAssessment, "assessments").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapPost(WithdrawRiskProfileAssessment, "assessments/{assessmentId:guid}/withdraw").RequireAuthorization(Policies.AdviceManage);
    }

    [EndpointSummary("Get a customer's risk profile")]
    [EndpointDescription("The current assessment, which is the one in force with the latest stated day, and one line for every assessment, withdrawn ones too. A Customer with no assessment reads as an empty list.")]
    public static async Task<Ok<CustomerRiskProfileDto>> GetCustomerRiskProfile(ISender sender, Guid customerId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerRiskProfileQuery(customerId)));

    [EndpointSummary("Get a risk profile assessment of a customer")]
    [EndpointDescription("One assessment with each question, the answer chosen, the score, the ceiling, the profile set and the reason. departure, aboveCeiling and profileOnList say what the record holds, not that it is right or wrong.")]
    public static async Task<Ok<RiskProfileAssessmentDto>> GetCustomerRiskProfileAssessment(
        ISender sender, Guid customerId, Guid assessmentId) =>
        TypedResults.Ok(await sender.Send(new GetCustomerRiskProfileAssessmentQuery(customerId, assessmentId)));

    [EndpointSummary("Record a risk profile assessment of a customer")]
    [EndpointDescription("One answer to each question of the firm's current questionnaire, with the day the Customer gave them. A null profile sets the one the answers give; another one needs a reason. An assessment is never changed: a change is a new one.")]
    public static async Task<Created<CreatedIdDto>> RecordRiskProfileAssessment(
        ISender sender, Guid customerId, RecordRiskProfileAssessmentCommand command)
    {
        var id = await sender.Send(command.For(customerId));
        return TypedResults.Created(
            $"/users/customers/{customerId}/risk-profile/assessments/{id}", new CreatedIdDto(id));
    }

    [EndpointSummary("Withdraw a risk profile assessment of a customer")]
    [EndpointDescription("For an assessment that was recorded by mistake. It stays on the file with who withdrew it, when and the note, and is not current any more. A withdrawal is not taken back.")]
    public static async Task<NoContent> WithdrawRiskProfileAssessment(
        ISender sender, Guid customerId, Guid assessmentId, WithdrawRiskProfileAssessmentCommand command)
    {
        await sender.Send(command.For(customerId, assessmentId));
        return TypedResults.NoContent();
    }
}
