namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What wrote a register line (docs/features/fund-dealing.md R19): why, the instruction that was dealt, and the
/// Transaction that moved the units on the account.</summary>
public sealed record UnitRegisterSource(UnitRegisterLineReason Reason, int? DealingInstructionId, int TransactionId)
{
    /// <summary>Fund-dealing R16: the units that a redemption by units asked for; none for any other source.</summary>
    public decimal? RequestedUnits { get; init; }

    /// <summary>Fund-pricing-errors R27: the compensation line, in the place of an instruction.</summary>
    public int? PricingErrorCompensationLineId { get; init; }

    /// <summary>Fund-pricing-errors R27: the units of a compensation line.</summary>
    public static UnitRegisterSource ForCompensation(int compensationLineId, int transactionId) =>
        new(UnitRegisterLineReason.PricingErrorCompensation, null, transactionId) { PricingErrorCompensationLineId = compensationLineId };

    /// <summary>Fund-tax R23: the tax line, in the place of an instruction.</summary>
    public int? FundTaxLineId { get; init; }

    /// <summary>Fund-tax R23: units cancelled for the tax of a tax line.</summary>
    public static UnitRegisterSource ForTax(int taxLineId, int transactionId) =>
        new(UnitRegisterLineReason.Tax, null, transactionId) { FundTaxLineId = taxLineId };

    /// <summary>Fund-tax R23: units issued for the credit of a tax line.</summary>
    public static UnitRegisterSource ForTaxCredit(int taxLineId, int transactionId) =>
        new(UnitRegisterLineReason.TaxCredit, null, transactionId) { FundTaxLineId = taxLineId };
}
