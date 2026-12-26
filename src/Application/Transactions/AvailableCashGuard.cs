using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Withdrawals R36, R37, orders R39, fund-dealing R9, advisory-fee-collection R17–R19: after a write a person starts
/// that lowers cash on a Custodial account, still under the Account lock, the cash <c>SUM</c> must cover the cash
/// reserved for open withdrawals, live buy orders and waiting applications, and the unpaid advisory fee. A write that
/// does not lower the cash is never refused for it (R18): available cash may be below 0 before it. External accounts
/// keep posting R9 only.
/// </summary>
internal static class AvailableCashGuard
{
    public static string Message(decimal reserved, string currency, int decimalPlaces) =>
        $"Available cash cannot become negative: {Amount(reserved, decimalPlaces)} {currency} is reserved for withdrawals, orders and applications.";

    /// <summary>R19: the message with the parts that are not 0.</summary>
    public static string Message(decimal reserved, decimal unpaidFee, string currency, int decimalPlaces) =>
        unpaidFee <= 0m
            ? Message(reserved, currency, decimalPlaces)
            : reserved <= 0m
                ? $"Available cash cannot become negative: {Amount(unpaidFee, decimalPlaces)} {currency} is an unpaid advisory fee."
                : $"Available cash cannot become negative: {Amount(reserved, decimalPlaces)} {currency} is reserved for withdrawals, orders and applications and {Amount(unpaidFee, decimalPlaces)} {currency} is an unpaid advisory fee.";

    /// <summary>R19: the sentence a withdrawal request and a buy order end with when an advisory fee is unpaid.</summary>
    public static string UnpaidSentence(decimal unpaidFee, string currency, int decimalPlaces) =>
        unpaidFee <= 0m ? string.Empty : $" An advisory fee of {Amount(unpaidFee, decimalPlaces)} {currency} is unpaid.";

    private static string Amount(decimal value, int decimalPlaces) =>
        value.ToString($"F{decimalPlaces}", CultureInfo.InvariantCulture);

    /// <summary>Throws 400 under <paramref name="errorKey"/> when the write lowered the cash by <paramref name="change"/>
    /// below 0 and <paramref name="cashSumAfter"/> is at or above zero but below the Account's reserved cash plus its
    /// unpaid advisory fee. A negative <c>SUM</c> is left to the caller's own refusal; a write that did not lower the
    /// cash passes (R18).</summary>
    public static async Task EnsureAsync(
        IApplicationDbContext db,
        ICurrencyCatalog currencies,
        Account account,
        decimal cashSumAfter,
        decimal change,
        CancellationToken cancellationToken,
        string errorKey = "")
    {
        if (account.CustodyMode != CustodyMode.Custodial || cashSumAfter < 0 || change >= 0m)
        {
            return;
        }

        var reserved = await AccountCash.ReservedAsync(db, account.Id, cancellationToken);
        var unpaid = await AccountCash.UnpaidAdvisoryFeeAsync(db, account.Id, cancellationToken);
        if (AvailableCash.Allows(cashSumAfter, reserved, unpaid))
        {
            return;
        }

        var currency = account.Currency.Trim();
        var places = currencies.TryGet(currency)?.DecimalPlaces ?? 2;
        throw new ValidationException([new ValidationFailure(errorKey, Message(reserved, unpaid, currency, places))]);
    }
}
