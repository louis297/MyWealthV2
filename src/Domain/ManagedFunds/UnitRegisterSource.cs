namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What wrote a register line (docs/features/fund-dealing.md R19): why, the instruction that was dealt, and the
/// Transaction that moved the units on the account.</summary>
public sealed record UnitRegisterSource(UnitRegisterLineReason Reason, int? DealingInstructionId, int TransactionId);
