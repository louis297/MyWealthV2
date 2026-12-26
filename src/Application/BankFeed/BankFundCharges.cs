using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankFeed;

/// <summary>
/// Fund-charges R28, R29: the statement lines of a fund bank account that carry the money of a fund charge payment to the firm,
/// or bring it back. The debit line posts the <c>Fee</c> on the account of the fund, and is the end: the firm bank account is not
/// read. The caller runs each inside its own database transaction, one line at a time.
/// </summary>
internal sealed class BankFundCharges(IApplicationDbContext db, TimeProvider time, FlowBookedAt flowBookedAt)
{
    /// <summary>R28: a debit line whose end-to-end id is the instruction id of a fund charge payment of the line's Tenant and bank
    /// account. True when the line was this case.</summary>
    public async Task<bool> ProcessPaidAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(line.EndToEndId, out var instruction))
        {
            return false;
        }

        var outgoing = await db.OutgoingPayments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.InstructionPublicId == instruction
                                         && row.Kind == OutgoingPaymentKind.FundCharge
                                         && row.TenantId == line.TenantId
                                         && row.ClientMoneyAccountId == line.ClientMoneyAccountId, cancellationToken);
        if (outgoing is null)
        {
            return false;
        }

        var asked = outgoing.Status == OutgoingPaymentStatus.Accepted
                    || (outgoing.Status == OutgoingPaymentStatus.Pending && outgoing.Attempts > 0);
        if (!asked || line.Amount != outgoing.Amount)
        {
            return await MismatchAsync(line, cancellationToken);
        }

        var payment = await db.FundChargePayments.IgnoreQueryFilters()
            .SingleAsync(row => row.Id == outgoing.FundChargePaymentId, cancellationToken);
        var expense = await db.FundExpenses.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == payment.FundExpenseId, cancellationToken);
        var payee = await db.FirmBankAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == payment.FirmBankAccountId, cancellationToken);

        // R28: it releases the payment's own reservation, so the available cash rule does not stop it.
        var account = await LockFundAccountAsync(payment, cancellationToken);
        var booking = await flowBookedAt.DecideAsync(
            new FlowEntry(account, line.ValueDate, line.PublicId, _ => -payment.Amount), cancellationToken);
        var fee = await PostAsync(
            Transaction.PostFundCharge(
                account, payment, expense, booking.BookedAt,
                new BankPayment(line.ValueDate, outgoing.Reference, payee.AccountName, AccountNumberMask.Mask(payee.AccountNumber))),
            cancellationToken);

        outgoing.MarkPaid();
        payment.MarkPaid(booking.Now, fee.Id);
        line.MarkFundCharge(account.Id, fee.Id, payment.Id, booking.Now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>R29: a credit line that returns the debit line of a <c>Paid</c> fund charge payment. True when the line was this
    /// case.</summary>
    public async Task<bool> ProcessReturnAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        var returned = await BankRecalls.ReturnedLineAsync(db, line, cancellationToken);
        if (returned is not
            {
                Direction: BankLineDirection.Debit, MatchMethod: StatementLineMatchMethod.FundCharge, FundChargePaymentId: int paymentId
            }
            || !Guid.TryParse(returned.EndToEndId, out var instruction))
        {
            return false;
        }

        var payment = await db.FundChargePayments.IgnoreQueryFilters().SingleAsync(row => row.Id == paymentId, cancellationToken);
        var outgoing = await db.OutgoingPayments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.InstructionPublicId == instruction && row.FundChargePaymentId == paymentId, cancellationToken);

        // A line that returned it before, or one of a payment that was paid again since.
        if (outgoing is not { Status: OutgoingPaymentStatus.Paid } || line.Amount != outgoing.Amount
            || payment.Status != FundChargePaymentStatus.Paid || payment.FeeTransactionId != returned.MatchedTransactionId)
        {
            return await MismatchAsync(line, cancellationToken);
        }

        var account = await LockFundAccountAsync(payment, cancellationToken);
        var now = time.GetUtcNow();
        var fee = await db.Transactions.IgnoreQueryFilters()
            .Include(row => row.CashLegs)
            .Include(row => row.FeeDetails)
            .Include(row => row.PaymentDetail)
            .SingleAsync(row => row.Id == payment.FeeTransactionId, cancellationToken);
        var cash = await TransactionCash.SumAsync(db, account.Id, cancellationToken);
        var reversal = await PostAsync(
            fee.Reverse(TransactionSource.FundChargePayment(payment.PublicId), now, new Dictionary<int, decimal> { [account.Id] = cash }),
            cancellationToken);

        outgoing.MarkReturned();
        payment.ReturnPayment();
        line.MarkFundChargeReturn(account.Id, reversal.Id, payment.Id, returned.Id, now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>The account of the fund in the payment's currency, which is its base currency, under its lock.</summary>
    private async Task<Account> LockFundAccountAsync(FundChargePayment payment, CancellationToken cancellationToken)
    {
        var accounts = db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == payment.TenantId && row.ManagedFundId == payment.ManagedFundId && row.Currency == payment.Currency);
        await db.LockAccountAsync(await accounts.Select(row => row.Id).SingleAsync(cancellationToken), cancellationToken);
        return await accounts.SingleAsync(cancellationToken);
    }

    /// <summary>Written by the platform, also when the processing runs outside the worker (deposit-matching R32).</summary>
    private async Task<Transaction> PostAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        transaction.CreatedBy = SystemActor.Name;
        foreach (var leg in transaction.CashLegs)
        {
            leg.CreatedBy = SystemActor.Name;
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
        return transaction;
    }

    private async Task<bool> MismatchAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        line.MarkPaymentMismatch();
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
