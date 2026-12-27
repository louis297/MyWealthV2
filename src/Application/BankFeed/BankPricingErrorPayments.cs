using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankFeed;

/// <summary>
/// Fund-pricing-errors R33: what the firm pays into a fund for a pricing error. The firm pays from its own bank, so the platform
/// knows the payment by its reference only. The caller runs it inside the line's own database transaction.
/// </summary>
internal sealed class BankPricingErrorPayments(IApplicationDbContext db, FlowBookedAt flowBookedAt)
{
    /// <summary>A credit transfer with no <c>returnOf</c> on a bank account of a fund, whose reference text, trimmed and without
    /// regard to case, is the reference of a pricing error of that fund. It is never a deposit. True when the line was this
    /// case.</summary>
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
        var error = await db.PricingErrors.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.TenantId == line.TenantId && row.FirmPaymentReference == key, cancellationToken);
        if (error is null || (await BankDeposits.PoolAsync(db, line, cancellationToken)).ManagedFundId != error.ManagedFundId)
        {
            return false;
        }

        if (error.FirmPaymentStatus != FirmPaymentStatus.AwaitingReceipt
            || line.Amount != error.FirmPaymentAmount
            || !string.Equals(line.Currency.Trim(), error.Currency.Trim(), StringComparison.OrdinalIgnoreCase)
            || await LockFundAccountAsync(error, cancellationToken) is not { } account)
        {
            line.MarkUnmatched(UnmatchedReason.SettlementMismatch);
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }

        var booking = await flowBookedAt.DecideAsync(BankDeposits.Entry(line, account), cancellationToken);
        var payment = Transaction.PostPricingErrorPayment(
            account, error, booking.BookedAt, new BankReceipt(line.ValueDate, line.ReferenceText, line.PayerName, line.PayerAccountMasked));
        payment.CreatedBy = SystemActor.Name;
        payment.CashLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
        db.Transactions.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        error.ReceiveFirmPayment(booking.Now, payment.Id);
        line.MarkPricingErrorPayment(error.Id, booking.Now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>The Open account of the fund in its base currency, under its lock.</summary>
    private async Task<Account?> LockFundAccountAsync(PricingError error, CancellationToken cancellationToken)
    {
        var accounts = db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == error.TenantId && row.ManagedFundId == error.ManagedFundId && row.Currency == error.Currency);
        if (await accounts.Select(row => (int?)row.Id).SingleOrDefaultAsync(cancellationToken) is not { } id)
        {
            return null;
        }

        await db.LockAccountAsync(id, cancellationToken);
        return await accounts.SingleOrDefaultAsync(row => row.Status == AccountStatus.Open, cancellationToken);
    }
}
