using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>
/// Goal-projections R1, R11 to R26: <c>POST /users/customers/{customerId}/goal-projections/preview</c>, what a projection gives
/// at this moment. It stores nothing. A class, not a record, with a <see cref="ToString"/> that names the Customer only, so the
/// request log prints no amount (R41).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class PreviewGoalProjectionQuery : GoalProjectionBody, IRequest<GoalProjectionDto>
{
    // Not public, so that a body that names it is refused.
    internal Guid CustomerId { get; private set; }

    /// <summary>Takes the Customer from the route.</summary>
    public PreviewGoalProjectionQuery For(Guid customerId)
    {
        CustomerId = customerId;
        return this;
    }

    public override string ToString() => $"{nameof(PreviewGoalProjectionQuery)} {{ CustomerId = {CustomerId} }}";
}

public class PreviewGoalProjectionQueryHandler : IRequestHandler<PreviewGoalProjectionQuery, GoalProjectionDto>
{
    public Task<GoalProjectionDto> Handle(PreviewGoalProjectionQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
