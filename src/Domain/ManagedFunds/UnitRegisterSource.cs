namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What wrote a register line (docs/features/fund-dealing.md R19): why, the instruction that was dealt, and the
/// Transaction that moved the units on the account.</summary>
public sealed record UnitRegisterSource(UnitRegisterLineReason Reason, int? DealingInstructionId, int TransactionId)
{
    /// <summary>Fund-pricing-errors R27: the compensation line, in the place of an instruction.</summary>
    public int? PricingErrorCompensationLineId { get; init; }

    /// <summary>Fund-pricing-errors R27: the units of a compensation line.</summary>
    public static UnitRegisterSource ForCompensation(int compensationLineId, int transactionId) =>
        new(UnitRegisterLineReason.PricingErrorCompensation, null, transactionId) { PricingErrorCompensationLineId = compensationLineId };
}
