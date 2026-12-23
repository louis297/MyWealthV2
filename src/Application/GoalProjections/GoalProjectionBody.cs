using System.Text.Json.Serialization;

namespace MyWealthV2.Application.GoalProjections;

/// <summary>Goal-projections §4.3: the seven inputs of a projection as sent, the body of the preview and an entry of an advice
/// record. A class, not a record, so that no log line prints it (R41).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class GoalProjectionBody
{
    public Guid? GoalId { get; init; }

    public string? Currency { get; init; }

    public List<Guid>? AccountIds { get; init; }

    public decimal? OtherAmount { get; init; }

    public decimal? ContributionPerYear { get; init; }

    public string? ReturnProfile { get; init; }

    /// <summary>Takes a fraction, so that one is refused at its key.</summary>
    public decimal? SpendingYears { get; init; }
}
