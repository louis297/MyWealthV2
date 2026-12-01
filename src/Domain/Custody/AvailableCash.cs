namespace MyWealthV2.Domain.Custody;

/// <summary>
/// Withdrawals R35–R37 and advisory-fee-collection R16: available cash is the cash balance minus the cash reserved for
/// open withdrawals and live buy orders minus the unpaid advisory fee, and may be below 0. Every write a person starts
/// that lowers cash on a Custodial account keeps it at or above zero, except the payout.
/// </summary>
public static class AvailableCash
{
    public static decimal Of(decimal cashSum, decimal reserved, decimal unpaidFee) => cashSum - reserved - unpaidFee;

    /// <summary>True when a cash <c>SUM</c> of <paramref name="cashSumAfter"/> leaves available cash at or above zero.</summary>
    public static bool Allows(decimal cashSumAfter, decimal reserved, decimal unpaidFee) => Of(cashSumAfter, reserved, unpaidFee) >= 0m;

    /// <summary>Orders R44: withdrawable cash is available cash minus the proceeds of sales that have not settled,
    /// and never below 0.</summary>
    public static decimal Withdrawable(decimal cashSum, decimal reserved, decimal unpaidFee, decimal unsettled) =>
        Math.Max(0m, Of(cashSum, reserved, unpaidFee) - unsettled);

    /// <summary>Orders R45: true when a cash <c>SUM</c> of <paramref name="cashSumAfter"/> leaves the proceeds of
    /// unsettled sales on the account: cash leaves for somewhere else only from withdrawable cash.</summary>
    public static bool AllowsLeaving(decimal cashSumAfter, decimal reserved, decimal unpaidFee, decimal unsettled) =>
        Of(cashSumAfter, reserved, unpaidFee) - unsettled >= 0m;

    /// <summary>Advisory fee collection R8: what the advisory fee run may take, the cash <c>SUM</c> minus the reserved
    /// cash, rounded down to the currency's decimals, and 0 when that is below 0. Unsettled proceeds count.</summary>
    public static decimal Collectable(decimal cashSum, decimal reserved, int decimalPlaces) =>
        Math.Max(0m, decimal.Round(cashSum - reserved, decimalPlaces, MidpointRounding.ToZero));
}
