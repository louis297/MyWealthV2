namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// What one fund charge accrued for one UTC day (docs/features/fund-charges.md R14 to R17), stored with the fund valuation
/// of that day. Written once and never changed.
/// </summary>
public class FundChargeAccrual
{
    private FundChargeAccrual()
    {
    }

    public long Id { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly Date { get; private set; }

    public FundChargeKind Kind { get; private set; }

    /// <summary>The expense of an <see cref="FundChargeKind.Expense"/> row.</summary>
    public int? FundExpenseId { get; private set; }

    /// <summary>The rate row of a <see cref="FundChargeKind.ManagementFee"/> row.</summary>
    public int? ManagementFeeRateId { get; private set; }

    public long FundValuationId { get; private set; }

    /// <summary>R13: the <c>assets</c> of the fund valuation, for a management fee.</summary>
    public decimal? Base { get; private set; }

    public decimal? RatePercent { get; private set; }

    /// <summary>Above 0, to 8 decimals.</summary>
    public decimal Amount { get; private set; }

    /// <summary>R17: <c>false</c> when the fee was accrued on a value with something left out.</summary>
    public bool Complete { get; private set; }

    public DateTimeOffset AccruedAt { get; private set; }

    /// <summary>R13, R14, R17: the management fee of the day of <paramref name="valuation"/>, on its assets as stored;
    /// <c>null</c> for an amount of 0. <paramref name="rate"/> is the rate of that day.</summary>
    public static FundChargeAccrual? ForManagementFee(FundValuation valuation, ManagementFeeRate rate, DateTimeOffset at) =>
        throw new NotImplementedException();

    /// <summary>R15: the daily amount of <paramref name="expense"/>, which accrues on the day of
    /// <paramref name="valuation"/>.</summary>
    public static FundChargeAccrual ForExpense(FundValuation valuation, FundExpense expense, DateTimeOffset at) =>
        throw new NotImplementedException();
}
