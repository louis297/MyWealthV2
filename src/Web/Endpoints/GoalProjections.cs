using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;

namespace MyWealthV2.Web.Endpoints;

/// <summary>Goal-projections §8: the preview of a projection, a sub-resource of <c>/users/customers/{customerId}</c>. A
/// projection is stored on an advice record only.</summary>
public class GoalProjections : IEndpointGroup
{
    public static string RoutePrefix => "/users/customers/{customerId:guid}/goal-projections";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapPost(PreviewGoalProjection, "preview").RequireAuthorization(Policies.AdviceManage);
    }

    [EndpointSummary("Preview the projection of a goal of a customer")]
    [EndpointDescription("An estimate, in today's money, of what the money that the caller names towards one goal of the fact find may be worth on the goal's day, with the assumptions of the firm and the valuations of this moment. It stores nothing and is no promise. A projection that cannot be worked out is a 200 with a result of null and the names of what it is missing.")]
    public static async Task<Ok<GoalProjectionDto>> PreviewGoalProjection(
        ISender sender, Guid customerId, PreviewGoalProjectionQuery query) =>
        TypedResults.Ok(await sender.Send(query.For(customerId)));
}
