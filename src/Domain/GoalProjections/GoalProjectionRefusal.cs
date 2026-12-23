namespace MyWealthV2.Domain.GoalProjections;

/// <summary>
/// Why a version of the projection assumptions or a goal projection cannot be taken: the key it is reported at and a message
/// that names the field and the rule, never the value that was sent (goal-projections R41).
/// </summary>
public sealed record GoalProjectionRefusal(string Field, string Message);
