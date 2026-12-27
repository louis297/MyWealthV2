using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>One source of the income of a fund on one day (docs/features/fund-income.md R10 to R17, R23): the row it read, what it
/// counts as and why, and its figures. The amounts are stored and not read back from their source, because the FIF treatment and
/// the rate are part of them. Never changed.</summary>
public class FundIncomeLine
{
    private FundIncomeLine()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public long FundIncomeId { get; private set; }

    public FundIncomeLineKind Kind { get; private set; }

    public FundIncomeLineStatus Status { get; private set; }

    public FundIncomeLineReason? Reason { get; private set; }

    /// <summary>The Instrument of a holding, a dividend or a disposal, and its FIF treatment as it was read.</summary>
    public int? InstrumentId { get; private set; }

    public FifTreatment? Treatment { get; private set; }

    /// <summary>The fund account of the line; none for a charge of the fund.</summary>
    public int? AccountId { get; private set; }

    /// <summary>The line of the stored valuation of the day before that a <see cref="FundIncomeLineKind.Holding"/> line read.</summary>
    public long? StoredValuationLineId { get; private set; }

    /// <summary>The entitlement of a <see cref="FundIncomeLineKind.Dividend"/> line.</summary>
    public long? CorporateActionEntitlementId { get; private set; }

    /// <summary>The Transaction of an <see cref="FundIncomeLineKind.Interest"/> or a <see cref="FundIncomeLineKind.Disposal"/>
    /// line.</summary>
    public int? TransactionId { get; private set; }

    /// <summary>The accrual row of a <see cref="FundIncomeLineKind.ManagementFee"/> or an <see cref="FundIncomeLineKind.Expense"/>
    /// line.</summary>
    public long? FundChargeAccrualId { get; private set; }

    /// <summary>The currency of <see cref="SourceAmount"/>.</summary>
    public string Currency { get; private set; } = string.Empty;

    /// <summary>The figure that the line read, in its own currency; none only for a holding that was not valued (R20).</summary>
    public decimal? SourceAmount { get; private set; }

    public decimal? FxRate { get; private set; }

    public DateOnly? FxDate { get; private set; }

    public string? FxSource { get; private set; }

    /// <summary>In NZD; none if and only if the line is <see cref="FundIncomeLineStatus.NotWorkedOut"/> (R20).</summary>
    public decimal? Amount { get; private set; }

    public decimal? Quantity { get; private set; }

    /// <summary>R11: the value of the holding at the end of the day before, in NZD.</summary>
    public decimal? OpeningValue { get; private set; }

    public decimal? FairDividendRate { get; private set; }

    public DateOnly? ExDay { get; private set; }

    /// <summary>R12: in NZD.</summary>
    public decimal? ImputationCredit { get; private set; }

    /// <summary>R12: in NZD.</summary>
    public decimal? ForeignTax { get; private set; }

    /// <summary>What the totals of the day read (R18, R19).</summary>
    public FundIncomeFigures Figures => new(Status, Amount, ImputationCredit, ForeignTax);

    /// <summary>R11: the holding <paramref name="holding"/> of the stored <paramref name="valuation"/> of the day before the day of
    /// income, folded at the rate row that <paramref name="account"/>, the line of that account in the fund valuation of the day
    /// before, stored. None for a treatment that gives nothing for being held.</summary>
    public static FundIncomeLine? ForHolding(
        FundValuationLine account, StoredValuation valuation, StoredValuationLine holding, FifTreatment treatment) => new();

    /// <summary>R12: the <paramref name="entitlement"/> of a fund account to <paramref name="dividend"/>, folded at the
    /// <paramref name="rate"/> of the day of income.</summary>
    public static FundIncomeLine ForDividend(
        CorporateActionEntitlement entitlement, CorporateAction dividend, FifTreatment treatment, FundIncomeRate rate) => new();

    /// <summary>R13: interest that the bank paid on the day of income.</summary>
    public static FundIncomeLine ForInterest(Transaction interest, FundIncomeRate rate) => new();

    /// <summary>R14: the proceeds of a sale that was booked on the day of income.</summary>
    public static FundIncomeLine ForDisposal(Transaction sale, FifTreatment treatment, FundIncomeRate rate) => new();

    /// <summary>R15: a fund charge of the day of income, a deduction in full.</summary>
    public static FundIncomeLine ForCharge(FundChargeAccrual accrual) => new();
}
