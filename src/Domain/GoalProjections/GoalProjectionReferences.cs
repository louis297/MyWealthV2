using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.GoalProjections;

/// <summary>What the ids of <see cref="GoalProjectionInputs"/> name, looked up and checked by the caller: the goals of the
/// working version of the Customer's fact find, the accounts of the Customer, and the current version of the firm's
/// assumptions.</summary>
public sealed class GoalProjectionReferences(
    IReadOnlyDictionary<Guid, int> goals, IReadOnlyDictionary<Guid, int> accounts, ProjectionAssumptionsVersion assumptions)
{
    public IReadOnlyDictionary<Guid, int> Goals { get; } = goals;

    public IReadOnlyDictionary<Guid, int> Accounts { get; } = accounts;

    public ProjectionAssumptionsVersion Assumptions { get; } = assumptions;
}
