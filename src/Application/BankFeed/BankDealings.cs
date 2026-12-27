using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankFeed;

/// <summary>
/// Fund-dealing R27 to R29: the statement lines that carry the money of a dealing settlement between the Customers' bank
/// account and that of a fund. A matched line names the settlement. The line on the fund's side also posts what the fund paid or
/// received on its account in the base currency; on the Customers' side nothing is posted, because the deals wrote it. The caller
/// runs each inside its own database transaction, one line at a time.
/// </summary>
internal sealed class BankDealings(IApplicationDbContext db, TimeProvider time, FlowBookedAt flowBookedAt)
{
    /// <summary>R27: a debit line whose end-to-end id is the instruction id of a dealing payment of the line's Tenant and bank
    /// account. True when the line was this case.</summary>
    public async Task<bool> ProcessPaidAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(line.EndToEndId, out var instruction))
        {
            return false;
        }

        var payment = await db.OutgoingPayments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.InstructionPublicId == instruction
                                         && row.Kind == OutgoingPaymentKind.DealingSettlement
                                         && row.TenantId == line.TenantId
                                         && row.ClientMoneyAccountId == line.ClientMoneyAccountId, cancellationToken);
        if (payment is null)
        {
            return false;
        }

        var asked = payment.Status == OutgoingPaymentStatus.Accepted
                    || (payment.Status == OutgoingPaymentStatus.Pending && payment.Attempts > 0);
        if (!asked || line.Amount != payment.Amount)
        {
            return await MismatchAsync(line, cancellationToken);
        }

        var settlement = await db.DealingSettlements.IgnoreQueryFilters()
            .SingleAsync(row => row.Id == payment.DealingSettlementId, cancellationToken);
        var now = time.GetUtcNow();
        if (settlement.Direction != DealingDirection.Applications)
        {
            // R27: it releases the settlement's own reservation, so the available cash rule does not stop it.
            var account = await LockFundAccountAsync(settlement, cancellationToken);
            var payee = await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == settlement.ReceivingAccountId, cancellationToken);
            var booking = await flowBookedAt.DecideAsync(
                new FlowEntry(account, line.ValueDate, line.PublicId, _ => -settlement.Amount), cancellationToken);
            now = booking.Now;
            await PostAsync(
                Transaction.PostDealingPayment(
                    settlement.TenantId, account.Id, account.Currency, settlement.Amount, booking.BookedAt,
                    TransactionSource.DealingSettlement(settlement.PublicId),
                    new BankPayment(line.ValueDate, payment.Reference, payee.AccountName, AccountNumberMask.Mask(payee.AccountNumber)),
                    settlement.Direction),
                cancellationToken);
        }

        payment.MarkPaid();
        settlement.MarkPaid(now);
        line.MarkDealingSettlement(settlement.Id, now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>R28: a credit transfer with no <c>returnOf</c> whose reference text, trimmed and without regard to case, is the
    /// reference of a dealing settlement that the line's bank account receives. It is dealing money, never a deposit. True when
    /// the line was this case.</summary>
    public async Task<bool> ProcessReceiptAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        var reference = line.ReferenceText?.Trim();
        if (line.Direction != BankLineDirection.Credit
            || line.Kind != StatementLineKind.Transfer
            || line.ReturnOfOutsideId is not null
            || string.IsNullOrEmpty(reference))
        {
            return false;
        }

        var key = reference.ToUpperInvariant();
        var settlement = await db.DealingSettlements.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.TenantId == line.TenantId && row.Reference == key, cancellationToken);
        if (settlement is null || settlement.ReceivingAccountId != line.ClientMoneyAccountId)
        {
            return false;
        }

        if (settlement.ReceivedAt is not null || line.Amount != settlement.Amount)
        {
            line.MarkUnmatched(UnmatchedReason.SettlementMismatch);
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }

        var now = time.GetUtcNow();
        if (settlement.Direction == DealingDirection.Applications)
        {
            var account = await LockFundAccountAsync(settlement, cancellationToken);
            var booking = await flowBookedAt.DecideAsync(BankDeposits.Entry(line, account), cancellationToken);
            now = booking.Now;
            await PostAsync(
                Transaction.PostDealingReceipt(
                    settlement.TenantId, account.Id, account.Currency, settlement.Amount, booking.BookedAt,
                    TransactionSource.DealingSettlement(settlement.PublicId),
                    new BankReceipt(line.ValueDate, line.ReferenceText, line.PayerName, line.PayerAccountMasked)),
                cancellationToken);
        }

        settlement.MarkReceived(now);
        line.MarkDealingSettlement(settlement.Id, now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>R29: a credit line that returns the debit line of a <c>Paid</c> dealing payment. True when the line was this
    /// case.</summary>
    public async Task<bool> ProcessReturnAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        var returned = await BankRecalls.ReturnedLineAsync(db, line, cancellationToken);
        if (returned is not
            {
                Direction: BankLineDirection.Debit, MatchMethod: StatementLineMatchMethod.DealingSettlement, DealingSettlementId: int settlementId
            }
            || !Guid.TryParse(returned.EndToEndId, out var instruction))
        {
            return false;
        }

        var settlement = await db.DealingSettlements.IgnoreQueryFilters().SingleAsync(row => row.Id == settlementId, cancellationToken);
        var payment = await db.OutgoingPayments.IgnoreQueryFilters()
            .SingleOrDefaultAsync(
                row => row.InstructionPublicId == instruction && row.DealingSettlementId == settlementId, cancellationToken);

        // R29: the money of a settlement that was received did not come back.
        if (payment is not { Status: OutgoingPaymentStatus.Paid } || line.Amount != payment.Amount
            || settlement.Status != DealingSettlementStatus.AwaitingReceipt)
        {
            return await MismatchAsync(line, cancellationToken);
        }

        var now = time.GetUtcNow();
        if (settlement.Direction != DealingDirection.Applications)
        {
            var account = await LockFundAccountAsync(settlement, cancellationToken);
            now = time.GetUtcNow();
            var paid = await db.Transactions.IgnoreQueryFilters()
                .Include(row => row.CashLegs)
                .Include(row => row.PaymentDetail)
                .Where(row => row.TenantId == settlement.TenantId && row.Type == TransactionType.TransferOut
                              && row.SourceKind == TransactionSourceKind.DealingSettlement && row.SourcePublicId == settlement.PublicId
                              && row.ReversedByTransactionId == null && row.CashLegs.Any(leg => leg.AccountId == account.Id))
                .SingleAsync(cancellationToken);
            var cash = await TransactionCash.SumAsync(db, account.Id, cancellationToken);
            await PostAsync(
                paid.Reverse(
                    TransactionSource.DealingSettlement(settlement.PublicId), now, new Dictionary<int, decimal> { [account.Id] = cash }),
                cancellationToken);
        }

        payment.MarkReturned();
        settlement.ReturnPayment();
        line.MarkDealingSettlementReturn(settlement.Id, returned.Id, now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>The account of the fund in the settlement's currency, which is its base currency, under its lock.</summary>
    private async Task<Account> LockFundAccountAsync(DealingSettlement settlement, CancellationToken cancellationToken)
    {
        var accounts = db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == settlement.TenantId && row.ManagedFundId == settlement.ManagedFundId
                          && row.Currency == settlement.Currency);
        await db.LockAccountAsync(await accounts.Select(row => row.Id).SingleAsync(cancellationToken), cancellationToken);
        return await accounts.SingleAsync(cancellationToken);
    }

    /// <summary>Written by the platform, also when the processing runs outside the worker (deposit-matching R32).</summary>
    private async Task PostAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        transaction.CreatedBy = SystemActor.Name;
        foreach (var leg in transaction.CashLegs)
        {
            leg.CreatedBy = SystemActor.Name;
        }

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> MismatchAsync(BankStatementLine line, CancellationToken cancellationToken)
    {
        line.MarkPaymentMismatch();
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
