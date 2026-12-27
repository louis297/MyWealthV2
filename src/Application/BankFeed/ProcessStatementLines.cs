using MyWealthV2.Application.AccountClosures;
using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankFeed;

/// <summary>
/// Processes every <c>Received</c> line of one connection, oldest first (bank-returns R2; ADR 0021 rule 8). A credit
/// line posts the deposit of a receipt that quotes one Custodial account's deposit reference, or is left unmatched
/// with a reason (deposit-matching R13, R15–R20, R32); a credit line that returns a payout reverses it (withdrawals
/// R42). A debit line is a payout (withdrawals R40), or a debit the platform did not cause, which goes to suspense
/// (bank-returns R4). Each line is one database transaction, guarded by the line's row version.
/// </summary>
public sealed class ProcessStatementLines(
    IApplicationDbContext db,
    ICurrencyCatalog catalog,
    TimeProvider time,
    FlowBookedAt flowBookedAt,
    ILogger<ProcessStatementLines> logger)
{
    public async Task RunAsync(string connection, CancellationToken cancellationToken = default)
    {
        var ids = await db.BankStatementLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.Connection == connection
                          && row.Status == BankStatementLineStatus.Received)
            .OrderBy(row => row.ReceivedAt)
            .ThenBy(row => row.Id)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in ids)
        {
            db.ClearTrackedChanges();
            try
            {
                await db.ExecuteInTransactionAsync(token => ProcessAsync(id, token), cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another writer changed the line; the next run sees it again if it is still Received (R13).
                logger.LogWarning("Statement line {LineId} changed while it was processed; it is skipped.", id);
            }
        }
    }

    private async Task ProcessAsync(int id, CancellationToken cancellationToken)
    {
        var line = await db.BankStatementLines.IgnoreQueryFilters()
            .SingleAsync(row => row.Id == id, cancellationToken);
        if (line.Status != BankStatementLineStatus.Received)
        {
            return;
        }

        // Interest-run R40: the bank's interest on the trust account is not a Customer's receipt; nothing is posted.
        // Managed-funds R23: on a fund bank account it is the income of the fund.
        if (line.Direction == BankLineDirection.Credit && line.Kind == StatementLineKind.Interest)
        {
            var pool = await BankDeposits.PoolAsync(db, line, cancellationToken);
            if (BankDeposits.IsFundInterest(line, pool))
            {
                await PostFundInterestAsync(line, pool, cancellationToken);
                return;
            }

            line.SetAsideAsBankInterest(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var payouts = new BankPayouts(db, time, catalog, flowBookedAt, logger);
        var dealings = new BankDealings(db, time, flowBookedAt);
        var charges = new BankFundCharges(db, time, flowBookedAt);
        if (line.Direction == BankLineDirection.Debit)
        {
            if (await payouts.ProcessDebitAsync(line, cancellationToken)
                || await new BankReturns(db, time).ProcessReturnPaidAsync(line, cancellationToken)
                || await new BankSettlements(db, time).ProcessPaidAsync(line, cancellationToken)
                || await dealings.ProcessPaidAsync(line, cancellationToken)
                || await charges.ProcessPaidAsync(line, cancellationToken))
            {
                return;
            }

            if (line.EndToEndId is null && line.ReturnOfOutsideId is not null)
            {
                await new BankRecalls(db, time).ProcessRecallAsync(line, cancellationToken);
                return;
            }

            // R4: a debit the platform did not cause is the firm's to explain, not a Customer's.
            line.MarkUnknown(UnmatchedReason.UnknownPayment);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (line.ReturnOfOutsideId is not null)
        {
            // R8: a credit that takes back a line other than a payment is a receipt again, for a person to place.
            if (!await payouts.ProcessReturnAsync(line, cancellationToken)
                && !await new BankSettlements(db, time).ProcessReturnAsync(line, cancellationToken)
                && !await dealings.ProcessReturnAsync(line, cancellationToken)
                && !await charges.ProcessReturnAsync(line, cancellationToken))
            {
                line.MarkUnknown(UnmatchedReason.UnknownReturn);
                await db.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        // Trade-settlement R19, fund-dealing R28, fund-pricing-errors R33: the broker's settlement cash, the money of a dealing
        // settlement and the firm's payment for a pricing error are checked before deposit matching.
        if (await new BankSettlements(db, time).ProcessReceiptAsync(line, cancellationToken)
            || await dealings.ProcessReceiptAsync(line, cancellationToken)
            || await new BankPricingErrorPayments(db, flowBookedAt).ProcessReceiptAsync(line, cancellationToken))
        {
            return;
        }

        // Dividends R24: the custodian's dividend receipt is checked next, before deposit matching.
        if (await new BankDividends(db, catalog, time).ProcessReceiptAsync(line, cancellationToken))
        {
            return;
        }

        var (account, reason) = await ChooseAsync(line, cancellationToken);
        if (account is null)
        {
            line.MarkUnmatched(reason!.Value);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        // Outside-date booking R33: the deposit takes the line's value date while that day is open for the Account.
        var booking = await flowBookedAt.DecideAsync(BankDeposits.Entry(line, account), cancellationToken);
        var deposit = await BankDeposits.PostAsync(db, line, account, booking.BookedAt, SystemActor.Name, cancellationToken);
        line.MarkMatched(account.Id, deposit.Id, booking.Now);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Managed-funds R23: posts the bank's interest on the account the fund has in the line's currency, or leaves the
    /// line in suspense with the first reason it cannot.</summary>
    private async Task PostFundInterestAsync(BankStatementLine line, CustodyPool pool, CancellationToken cancellationToken)
    {
        var accountId = await db.Accounts.IgnoreQueryFilters().CustodialIn(pool)
            .Where(row => row.Currency == line.Currency)
            .Select(row => (int?)row.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (accountId is not int id)
        {
            line.MarkUnmatched(UnmatchedReason.NoFundAccount);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        await db.LockAccountAsync(id, cancellationToken);
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == id, cancellationToken);
        if (account.Status == AccountStatus.Closed || !BankDeposits.AmountFits(catalog, line))
        {
            line.MarkUnmatched(
                account.Status == AccountStatus.Closed ? UnmatchedReason.AccountClosed : UnmatchedReason.AmountPrecision);
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var booking = await flowBookedAt.DecideAsync(BankDeposits.Entry(line, account), cancellationToken);
        var interest = await BankDeposits.PostAsync(db, line, account, booking.BookedAt, SystemActor.Name, cancellationToken);
        line.MarkBankInterest(account.Id, interest.Id, booking.Now);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R15–R18: the one Account the line names, or the first reason it is not matched.</summary>
    private async Task<(Account? Account, UnmatchedReason? Reason)> ChooseAsync(
        BankStatementLine line,
        CancellationToken cancellationToken)
    {
        var candidates = DepositReferenceScanner.Candidates(line.ReferenceText);
        if (candidates.Count == 0)
        {
            return (null, UnmatchedReason.NoReference);
        }

        var pool = await BankDeposits.PoolAsync(db, line, cancellationToken);
        var accounts = await BankDeposits.AccountsAsync(db, pool, candidates, cancellationToken);
        if (accounts.Count == 0)
        {
            return (null, UnmatchedReason.UnknownReference);
        }

        if (accounts.Count > 1)
        {
            return (null, UnmatchedReason.SeveralReferences);
        }

        if (await BankDeposits.IsOfAFundWithAUnitAsync(db, accounts[0], cancellationToken))
        {
            return (null, UnmatchedReason.FundHasUnit);
        }

        await db.LockAccountAsync(accounts[0].Id, cancellationToken);

        // Read again under the lock, so the checks see the row as it is now.
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == accounts[0].Id, cancellationToken);
        if (!string.Equals(account.Currency.Trim(), line.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return (null, UnmatchedReason.CurrencyMismatch);
        }

        if (account.Status == AccountStatus.Closed)
        {
            return (null, UnmatchedReason.AccountClosed);
        }

        // Account closure R14: nothing is posted to a closing account; the receipt waits in suspense.
        if (await AccountClosing.IsClosingAsync(db, account.Id, cancellationToken))
        {
            return (null, UnmatchedReason.AccountClosing);
        }

        // Managed-funds R22: the two checks on the Customer do not apply to a fund account.
        if (await BankDeposits.CustomerAsync(db, account, cancellationToken) is { } customer)
        {
            if (BankDeposits.IsDisabled(customer))
            {
                return (null, UnmatchedReason.CustomerDisabled);
            }

            // Due-diligence-decision R33, R36: nothing comes in for a restricted Customer; the receipt waits in suspense.
            if (await CustomerRestrictions.IsRestrictedAsync(db, customer.Id, cancellationToken))
            {
                return (null, UnmatchedReason.CustomerRestricted);
            }
        }

        if (!BankDeposits.AmountFits(catalog, line))
        {
            return (null, UnmatchedReason.AmountPrecision);
        }

        return (account, null);
    }
}
