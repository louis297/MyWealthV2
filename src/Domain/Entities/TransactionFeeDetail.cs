namespace MyWealthV2.Domain.Entities;

/// <summary>
/// The fee behind one <see cref="CashLegRole.Fee"/> cash leg (trade-fees R18): kind, schedule, basis and fee in the
/// quote currency. Exactly one per <c>Fee</c> leg; immutable after create.
/// </summary>
public class TransactionFeeDetail
{
    private TransactionFeeDetail()
    {
    }

    public int CashLegId { get; private set; }

    public int TenantId { get; private set; }

    public int TransactionId { get; private set; }

    public FeeKind Kind { get; private set; }

    public int? TradeFeeScheduleId { get; private set; }

    /// <summary>Advisory-fee-collection R11: the advisory fee charge an <c>Advisory</c> fee was collected for; set if and
    /// only if the kind is <c>Advisory</c>.</summary>
    public int? AdvisoryFeeChargeId { get; private set; }

    /// <summary>Fund-charges R30: the fund charge payment that a <c>Management</c> or a <c>FundExpense</c> fee paid; set if and
    /// only if the kind is one of the two.</summary>
    public int? FundChargePaymentId { get; private set; }

    public decimal BasisAmount { get; private set; }

    public decimal FeeAmount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    internal static TransactionFeeDetail Create(
        int tenantId,
        FeeKind kind,
        int? scheduleId,
        decimal basisAmount,
        decimal feeAmount,
        string currency) =>
        new()
        {
            TenantId = tenantId,
            Kind = kind,
            TradeFeeScheduleId = scheduleId,
            BasisAmount = basisAmount,
            FeeAmount = feeAmount,
            Currency = currency
        };

    /// <summary>Advisory-fee-collection R11: the detail of an <c>Advisory</c> fee, which names its charge and no
    /// schedule.</summary>
    internal static TransactionFeeDetail CreateAdvisory(
        int tenantId,
        int chargeId,
        decimal basisAmount,
        decimal feeAmount,
        string currency)
    {
        var detail = Create(tenantId, FeeKind.Advisory, null, basisAmount, feeAmount, currency);
        detail.AdvisoryFeeChargeId = chargeId;
        return detail;
    }

    /// <summary>Fund-charges R30: the detail of a <c>Management</c> or a <c>FundExpense</c> fee, which names the fund charge
    /// payment, no schedule and no advisory fee charge.</summary>
    internal static TransactionFeeDetail CreateFundCharge(
        int tenantId,
        FeeKind kind,
        int fundChargePaymentId,
        decimal basisAmount,
        decimal feeAmount,
        string currency)
    {
        var detail = Create(tenantId, kind, null, basisAmount, feeAmount, currency);
        detail.FundChargePaymentId = fundChargePaymentId;
        return detail;
    }

    /// <summary>A new row with the same values, for the matching leg of a Reversal (trade-fees R19).</summary>
    internal TransactionFeeDetail Copy()
    {
        var copy = Create(TenantId, Kind, TradeFeeScheduleId, BasisAmount, FeeAmount, Currency);
        copy.AdvisoryFeeChargeId = AdvisoryFeeChargeId;
        copy.FundChargePaymentId = FundChargePaymentId;
        return copy;
    }
}
