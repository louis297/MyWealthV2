namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Where an instruction is (docs/features/fund-dealing.md R12). Only <see cref="Waiting"/> ever changes.</summary>
public enum DealingInstructionStatus
{
    Waiting = 0,
    Dealt = 1,
    Cancelled = 2,
    Rejected = 3
}
