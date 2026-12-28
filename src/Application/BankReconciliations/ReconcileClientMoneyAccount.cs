using System.Data;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.CorporateActions;
using MyWealthV2.Domain.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Orders;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.BankReconciliations;

/// <summary>Runs one bank reconciliation of a client money account or of a fund bank account (bank-reconciliation R6–R15;
/// managed-funds R32).</summary>
public interface IReconcileClientMoneyAccount
{
    /// <summary>Reads the inputs at SNAPSHOT, computes the run and stores it; answers the run's PublicId.</summary>
    Task<Guid> RunAsync(
        int clientMoneyAccountId,
        ReconciliationTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken);
}

/// <summary>
/// R6: reads local tables only, in one SNAPSHOT transaction across the Tenant of the client money account, and stores
/// the run in its own transaction. The tenant filter is not relied on: every read names the account's Tenant, so the
/// service runs the same on <c>webapi</c> and on <c>worker</c>.
/// </summary>
public sealed class ReconcileClientMoneyAccount(IApplicationDbContext db, TimeProvider time) : IReconcileClientMoneyAccount
{
    private static readonly BankStatementLineStatus[] ItemStatuses =
    [
        BankStatementLineStatus.Received,
        BankStatementLineStatus.Unmatched,
        BankStatementLineStatus.Ignored,
        BankStatementLineStatus.ReturnRequested,
        BankStatementLineStatus.ReturnSent
    ];

    private static readonly WithdrawalStatus[] OpenWithdrawals =
        [WithdrawalStatus.Requested, WithdrawalStatus.Approved, WithdrawalStatus.Sent];

    public async Task<Guid> RunAsync(
        int clientMoneyAccountId,
        ReconciliationTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        ReconciliationInputs? inputs = null;
        var at = time.GetUtcNow();
        await db.ExecuteInTransactionAsync(IsolationLevel.Snapshot, async token =>
        {
            at = time.GetUtcNow();
            inputs = await ReadAsync(clientMoneyAccountId, token);
        }, cancellationToken);

        var run = BankReconciliation.Compute(inputs!, trigger, ranByUserId, at);

        // The daily job runs as the worker's system user, also when the service is called outside the worker.
        run.CreatedBy = SystemActor.Name;
        db.BankReconciliations.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        return run.PublicId;
    }

    private async Task<ReconciliationInputs> ReadAsync(int clientMoneyAccountId, CancellationToken cancellationToken)
    {
        var account = await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == clientMoneyAccountId, cancellationToken);
        var tenantId = account.TenantId;
        var currency = account.Currency;

        // Managed-funds R32: the other side is the Custodial accounts of the account's own pool, never of another one.
        var poolAccounts = db.Accounts.IgnoreQueryFilters().CustodialIn(CustodyPool.Of(account));
        var cursor = await db.BankFeedCursors.AsNoTracking()
            .SingleOrDefaultAsync(row => row.ClientMoneyAccountId == account.Id, cancellationToken);

        var accountLines = db.BankStatementLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ClientMoneyAccountId == account.Id);
        var linesTotal = await accountLines
            .SumAsync(row => (decimal?)(row.Direction == BankLineDirection.Credit ? row.Amount : -row.Amount), cancellationToken) ?? 0m;
        var lines = await accountLines
            .Where(row => ItemStatuses.Contains(row.Status))
            .Select(row => new ReconciliationLine(
                row.Id, row.Direction, row.ValueDate, row.Amount, row.Status, row.UnmatchedReason, row.LastActionNote, row.Kind))
            .ToListAsync(cancellationToken);

        // Migration-batches R32: a line that funds a batch not posted yet is money the ledger does not hold yet.
        var migrationLines = await (
                from row in accountLines
                join batch in db.MigrationBatches.IgnoreQueryFilters() on row.MigrationBatchId equals (int?)batch.Id
                where row.Status == BankStatementLineStatus.Matched && batch.Status != MigrationBatchStatus.Posted
                select new ReconciliationLine(
                    row.Id, row.Direction, row.ValueDate, row.Amount, row.Status, row.UnmatchedReason, row.LastActionNote, row.Kind,
                    true))
            .ToListAsync(cancellationToken);
        lines.AddRange(migrationLines);

        // R8: every cash leg of every role on the pool's Custodial accounts in the currency, whatever their status.
        var custodialLegs =
            from leg in db.TransactionCashLegs.IgnoreQueryFilters()
            join cashAccount in poolAccounts on leg.AccountId equals cashAccount.Id
            where leg.TenantId == tenantId && leg.Currency == currency
            select leg;
        var custodialCash = await custodialLegs.SumAsync(leg => (decimal?)leg.Amount, cancellationToken) ?? 0m;

        // Interest-run R41: the legs of interest postings are their own two items, by role, not ledger cash.
        var interestLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where transaction.SourceKind == TransactionSourceKind.InterestRun
                select new { leg.TransactionId, leg.Role, leg.Amount })
            .ToListAsync(cancellationToken);
        var interestTransactions = interestLegs.Select(leg => leg.TransactionId).ToHashSet();

        // Dividends R44, R45: the legs of a Dividend are read on their own. Its RWT and NRWT legs are tax withheld; the
        // Principal, Reinvestment and foreign tax legs of a dividend received on this account in this currency are
        // what it credited; every other leg stays ledger cash.
        var dividendLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                join detail in db.TransactionDividendDetails.IgnoreQueryFilters() on transaction.Id equals detail.TransactionId
                join tax in db.TransactionTaxDetails.IgnoreQueryFilters() on leg.Id equals tax.CashLegId into taxes
                from tax in taxes.DefaultIfEmpty()
                where transaction.Type == TransactionType.Dividend
                select new
                {
                    leg.TransactionId,
                    leg.Role,
                    leg.Amount,
                    TaxKind = tax == null ? (TaxKind?)null : tax.Kind,
                    DetailCurrency = detail.Currency,
                    transaction.SourcePublicId
                })
            .ToListAsync(cancellationToken);
        var receivedDividends = await (
                from action in db.CorporateActions.IgnoreQueryFilters()
                join line in accountLines on action.ReceiptLineId equals (int?)line.Id
                where action.Kind == CorporateActionKind.Dividend
                select new
                {
                    action.PublicId,
                    Received = action.ReceivedAmount ?? 0m,
                    HasPending = PoolEntitlements.OfCustomers(db)
                        .Any(entitlement => entitlement.CorporateActionId == action.Id && entitlement.Status == EntitlementStatus.Pending)
                })
            .ToListAsync(cancellationToken);

        // Managed-funds R28: on a fund bank account the receipt is that of the fund's one entitlement.
        receivedDividends.AddRange(await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters()
                join line in accountLines on entitlement.ReceiptLineId equals (int?)line.Id
                join action in db.CorporateActions.IgnoreQueryFilters() on entitlement.CorporateActionId equals action.Id
                select new
                {
                    action.PublicId,
                    Received = entitlement.ReceivedAmount ?? 0m,
                    HasPending = entitlement.Status == EntitlementStatus.Pending
                })
            .ToListAsync(cancellationToken));
        var receivedIds = receivedDividends.Select(row => (Guid?)row.PublicId).ToHashSet();
        var dividendTax = dividendLegs
            .Where(leg => leg.Role == CashLegRole.Tax && leg.TaxKind is TaxKind.Rwt or TaxKind.Nrwt)
            .ToList();
        var dividendCredited = dividendLegs
            .Where(leg => !dividendTax.Contains(leg)
                          && receivedIds.Contains(leg.SourcePublicId)
                          && string.Equals(leg.DetailCurrency.Trim(), currency.Trim(), StringComparison.Ordinal))
            .ToList();
        var dividendLedger = dividendLegs
            .Except(dividendTax)
            .Except(dividendCredited)
            .GroupBy(leg => leg.TransactionId)
            .Select(group => group.Sum(leg => leg.Amount))
            .ToList();
        var dividends = receivedDividends
            .Select(row => new ReconciliationDividend(
                row.Received,
                dividendCredited.Where(leg => leg.SourcePublicId == row.PublicId).Sum(leg => leg.Amount),
                row.HasPending))
            .ToList();

        // Advisory-fee-collection R31: the Fee legs of the Transactions with a fee of kind Advisory are their own known
        // difference, AdvisoryFees: the fees the firm has collected and not taken out of the trust account.
        var advisoryFeeLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where transaction.Type == TransactionType.Fee
                      && db.TransactionFeeDetails.IgnoreQueryFilters().Any(detail =>
                          detail.TransactionId == transaction.Id && detail.Kind == FeeKind.Advisory)
                select new { leg.TransactionId, leg.Amount })
            .ToListAsync(cancellationToken);

        // R10: the legs split by the client money account their BankFeed or Payment source belongs to, and by type.
        var perTransaction = await (
                from leg in custodialLegs
                where !db.Transactions.IgnoreQueryFilters().Any(transaction =>
                    transaction.Id == leg.TransactionId
                    && (transaction.SourceKind == TransactionSourceKind.InterestRun
                        || transaction.Type == TransactionType.Dividend
                        || (transaction.Type == TransactionType.Fee
                            && db.TransactionFeeDetails.IgnoreQueryFilters().Any(detail =>
                                detail.TransactionId == transaction.Id && detail.Kind == FeeKind.Advisory))))
                group leg by leg.TransactionId
                into legs
                select new { TransactionId = legs.Key, Sum = legs.Sum(leg => leg.Amount) })
            .ToListAsync(cancellationToken);
        // Trade-settlement R23: the legs of an order fill (and of its Reversal) follow the fill's order. An order that
        // settles through this account makes its own items; one that settles through another account is that
        // account's cash; any other fill, a set-aside settlement and a break resolved by hand stay in Trades.
        var fillLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where transaction.SourceKind == TransactionSourceKind.OrderFill && transaction.ExecutionDetail != null
                select new { leg.TransactionId, leg.Role, leg.Amount, transaction.ExecutionDetail!.FillPublicId })
            .ToListAsync(cancellationToken);
        var fillIds = fillLegs.Select(leg => leg.FillPublicId).Distinct().ToList();
        var fillStates = await (
                from fill in db.OrderFills.IgnoreQueryFilters()
                join order in db.Orders.IgnoreQueryFilters() on fill.OrderId equals order.Id
                where fill.TenantId == tenantId && fillIds.Contains(fill.PublicId)
                select new
                {
                    fill.PublicId,
                    order.ClientMoneyAccountId,
                    fill.BreakOutcome,
                    SettlementStatus = db.TradeSettlements.IgnoreQueryFilters()
                        .Where(settlement => settlement.Id == fill.TradeSettlementId)
                        .Select(settlement => (TradeSettlementStatus?)settlement.Status)
                        .FirstOrDefault()
                })
            .ToDictionaryAsync(row => row.PublicId, cancellationToken);
        var settledHere = new HashSet<int>();
        var throughOther = new Dictionary<int, int>();
        var (unsettled, needingAction, fees) = (new Bucket(), new Bucket(), new Bucket());
        foreach (var legs in fillLegs.GroupBy(leg => leg.TransactionId))
        {
            if (!fillStates.TryGetValue(legs.First().FillPublicId, out var state)
                || state.ClientMoneyAccountId is null
                || state.SettlementStatus == TradeSettlementStatus.SetAside
                || state.BreakOutcome == FillBreakOutcome.ResolvedByHand)
            {
                continue;
            }

            var settlesThrough = state.ClientMoneyAccountId.Value;

            if (settlesThrough != account.Id)
            {
                throughOther[legs.Key] = settlesThrough;
                continue;
            }

            settledHere.Add(legs.Key);
            var principal = state.SettlementStatus == TradeSettlementStatus.Completed
                ? null
                : state.SettlementStatus is TradeSettlementStatus.PaymentFailed or TradeSettlementStatus.Disputed
                  || state.BreakOutcome == FillBreakOutcome.NotApplied
                    ? needingAction
                    : unsettled;
            foreach (var leg in legs)
            {
                (leg.Role == CashLegRole.Fee ? fees : principal)?.Add(legs.Key, leg.Amount);
            }
        }

        // Trade-settlement R24: fills the broker settled and the bank paid, which the ledger has not booked yet.
        var unbookedFills = await (
                from fill in db.OrderFills.IgnoreQueryFilters()
                join order in db.Orders.IgnoreQueryFilters() on fill.OrderId equals order.Id
                join settlement in db.TradeSettlements.IgnoreQueryFilters() on fill.TradeSettlementId equals (int?)settlement.Id
                where settlement.TenantId == tenantId
                      && settlement.ClientMoneyAccountId == account.Id
                      && settlement.Status == TradeSettlementStatus.Completed
                      && fill.Status == OrderFillStatus.Pending
                select new { order.Side, fill.Quantity, fill.Price })
            .ToListAsync(cancellationToken);

        // Trade-settlement R25: information, not items.
        var openSettlements = await db.TradeSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ClientMoneyAccountId == account.Id
                          && (row.Status == TradeSettlementStatus.AwaitingPayment
                              || row.Status == TradeSettlementStatus.AwaitingReceipt
                              || row.Status == TradeSettlementStatus.PaymentFailed
                              || row.Status == TradeSettlementStatus.Disputed))
            .Select(row => row.NetAmount)
            .ToListAsync(cancellationToken);

        // Fund-dealing R35: the legs of a deal follow its settlement. One whose line on this account is matched is explained by
        // that line; one whose line is on another bank account of the pool is that account's cash; any other waits. A payment
        // that came back leaves two lines that add up to 0. The leg of a compensation follows the settlement of its line
        // (fund-pricing-errors R35).
        var dealLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where transaction.SourceKind == TransactionSourceKind.DealingInstruction
                      || transaction.SourceKind == TransactionSourceKind.PricingErrorCompensation
                select new
                {
                    leg.TransactionId,
                    leg.Amount,
                    SettlementId = transaction.SourceKind == TransactionSourceKind.DealingInstruction
                        ? db.DealingInstructions.IgnoreQueryFilters()
                            .Where(instruction => instruction.TenantId == tenantId && instruction.PublicId == transaction.SourcePublicId)
                            .Select(instruction => instruction.DealingSettlementId)
                            .FirstOrDefault()
                        : db.PricingErrorCompensationLines.IgnoreQueryFilters()
                            .Where(line => line.TenantId == tenantId && line.PublicId == transaction.SourcePublicId)
                            .Select(line => line.DealingSettlementId)
                            .FirstOrDefault()
                })
            .ToListAsync(cancellationToken);
        var dealt = dealLegs.Select(leg => leg.TransactionId).ToHashSet();
        var dealingLines = dealLegs.Count == 0
            ? []
            : (await (
                    from line in db.BankStatementLines.IgnoreQueryFilters()
                    join bank in db.ClientMoneyAccounts.IgnoreQueryFilters() on line.ClientMoneyAccountId equals bank.Id
                    where line.TenantId == tenantId && line.DealingSettlementId != null && line.Currency == currency
                          && line.Status == BankStatementLineStatus.Matched && bank.ManagedFundId == account.ManagedFundId
                    group line by new { line.DealingSettlementId, line.ClientMoneyAccountId }
                    into byAccount
                    select new
                    {
                        byAccount.Key.DealingSettlementId,
                        byAccount.Key.ClientMoneyAccountId,
                        Sum = byAccount.Sum(line => line.Direction == BankLineDirection.Credit ? line.Amount : -line.Amount)
                    })
                .ToListAsync(cancellationToken))
            .Where(row => row.Sum != 0m)
            .ToDictionary(row => row.DealingSettlementId!.Value, row => row.ClientMoneyAccountId);
        var unsettledDeals = new Bucket();
        foreach (var leg in dealLegs)
        {
            if (leg.SettlementId is not int settlementId || !dealingLines.TryGetValue(settlementId, out var through))
            {
                unsettledDeals.Add(leg.TransactionId, leg.Amount);
            }
            else if (through != account.Id)
            {
                throughOther[leg.TransactionId] = through;
                dealt.Remove(leg.TransactionId);
            }
        }

        var openDealings = await db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.Status != DealingSettlementStatus.Completed
                          && (row.ClientMoneyAccountId == account.Id || row.FundBankAccountId == account.Id))
            .Select(row => row.Amount)
            .ToListAsync(cancellationToken);

        // Migration-batches R32: the opening cash of a posted batch came in through its funding lines. It is split by
        // the client money account of those lines; what they do not cover stays other ledger cash.
        var migrationLegs = await (
                from leg in custodialLegs
                join transaction in db.Transactions.IgnoreQueryFilters() on leg.TransactionId equals transaction.Id
                where transaction.SourceKind == TransactionSourceKind.Migration
                select new { leg.TransactionId, leg.Amount, transaction.SourcePublicId })
            .ToListAsync(cancellationToken);
        var migrationLedger = new List<ReconciliationLedgerCash>();
        foreach (var batchLegs in migrationLegs.GroupBy(leg => leg.SourcePublicId))
        {
            var count = batchLegs.Select(leg => leg.TransactionId).Distinct().Count();
            var funding = await (
                    from line in db.BankStatementLines.IgnoreQueryFilters()
                    join batch in db.MigrationBatches.IgnoreQueryFilters() on line.MigrationBatchId equals (int?)batch.Id
                    where batch.TenantId == tenantId && batch.PublicId == batchLegs.Key
                          && line.Status == BankStatementLineStatus.Matched && line.Currency == currency
                    group line by line.ClientMoneyAccountId
                    into byAccount
                    select new { ClientMoneyAccountId = byAccount.Key, Sum = byAccount.Sum(line => line.Amount) })
                .ToListAsync(cancellationToken);
            var remainder = batchLegs.Sum(leg => leg.Amount);
            foreach (var part in funding)
            {
                migrationLedger.Add(new ReconciliationLedgerCash(TransactionType.Opening, null, part.ClientMoneyAccountId, part.Sum, count));
                remainder -= part.Sum;
            }

            if (remainder != 0m)
            {
                migrationLedger.Add(new ReconciliationLedgerCash(TransactionType.Opening, null, null, remainder, count));
            }
        }

        var migrated = migrationLegs.Select(leg => leg.TransactionId).ToHashSet();
        perTransaction = perTransaction
            .Where(row => !settledHere.Contains(row.TransactionId) && !migrated.Contains(row.TransactionId) && !dealt.Contains(row.TransactionId))
            .ToList();
        var transactionIds = perTransaction.Select(row => row.TransactionId).ToList();
        var transactions = await (
                from transaction in db.Transactions.IgnoreQueryFilters()
                where transaction.TenantId == tenantId && transactionIds.Contains(transaction.Id)
                select new
                {
                    transaction.Id,
                    transaction.Type,
                    OriginalType = db.Transactions.IgnoreQueryFilters()
                        .Where(original => original.Id == transaction.OriginalTransactionId)
                        .Select(original => (TransactionType?)original.Type)
                        .FirstOrDefault(),
                    Through = transaction.SourceKind == TransactionSourceKind.BankFeed
                        ? db.BankStatementLines.IgnoreQueryFilters()
                            .Where(line => line.TenantId == tenantId && line.PublicId == transaction.SourcePublicId)
                            .Select(line => (int?)line.ClientMoneyAccountId)
                            .FirstOrDefault()
                        : transaction.SourceKind == TransactionSourceKind.Payment
                            ? (from withdrawal in db.Withdrawals.IgnoreQueryFilters()
                               join payment in db.OutgoingPayments.IgnoreQueryFilters() on withdrawal.Id equals payment.WithdrawalId
                               where withdrawal.TenantId == tenantId
                                     && withdrawal.PublicId == transaction.SourcePublicId
                                     && payment.Kind == OutgoingPaymentKind.Withdrawal
                               select (int?)payment.ClientMoneyAccountId).FirstOrDefault()
                            // Fund-dealing R35: what the fund paid or received is on its own bank account.
                            : transaction.SourceKind == TransactionSourceKind.DealingSettlement
                                ? db.DealingSettlements.IgnoreQueryFilters()
                                    .Where(settlement => settlement.TenantId == tenantId && settlement.PublicId == transaction.SourcePublicId)
                                    .Select(settlement => settlement.FundBankAccountId)
                                    .FirstOrDefault()
                                // Fund-charges R31: so is what it paid the firm.
                                : transaction.SourceKind == TransactionSourceKind.FundChargePayment
                                    ? db.FundChargePayments.IgnoreQueryFilters()
                                        .Where(payment => payment.TenantId == tenantId && payment.PublicId == transaction.SourcePublicId)
                                        .Select(payment => payment.FundBankAccountId)
                                        .FirstOrDefault()
                                    // Fund-pricing-errors R35: and what the firm paid it for a pricing error.
                                    : transaction.SourceKind == TransactionSourceKind.PricingErrorPayment
                                        ? (from error in db.PricingErrors.IgnoreQueryFilters()
                                           join line in db.BankStatementLines.IgnoreQueryFilters() on error.Id equals line.PricingErrorId
                                           where error.TenantId == tenantId && error.PublicId == transaction.SourcePublicId
                                                 && line.Status == BankStatementLineStatus.Matched
                                           select (int?)line.ClientMoneyAccountId).FirstOrDefault()
                                        // Fund-tax R35: and the tax of its unit holders.
                                        : transaction.SourceKind == TransactionSourceKind.FundTaxPayment
                                            ? (from quarter in db.FundTaxQuarters.IgnoreQueryFilters()
                                               join line in db.BankStatementLines.IgnoreQueryFilters()
                                                   on quarter.PaymentStatementLineId equals (int?)line.Id
                                               where quarter.TenantId == tenantId && quarter.PublicId == transaction.SourcePublicId
                                               select (int?)line.ClientMoneyAccountId).FirstOrDefault()
                                            : null
                })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var ledger = perTransaction
            .Select(row => (Sum: row.Sum, Info: transactions[row.TransactionId],
                Through: throughOther.TryGetValue(row.TransactionId, out var other) ? other : transactions[row.TransactionId].Through))
            .GroupBy(row => (row.Info.Type, row.Info.OriginalType, row.Through))
            .Select(group => new ReconciliationLedgerCash(
                group.Key.Type, group.Key.OriginalType, group.Key.Through, group.Sum(row => row.Sum), group.Count()))
            .Concat(migrationLedger)
            .Concat(dividendLedger.Count == 0
                ? []
                : [new ReconciliationLedgerCash(TransactionType.Dividend, null, null, dividendLedger.Sum(), dividendLedger.Count)])
            .ToList();

        // R14: information, not items.
        var reserved = await (
                from withdrawal in db.Withdrawals.IgnoreQueryFilters()
                join cashAccount in poolAccounts on withdrawal.AccountId equals cashAccount.Id
                where withdrawal.TenantId == tenantId
                      && withdrawal.Currency == currency
                      && OpenWithdrawals.Contains(withdrawal.Status)
                select (decimal?)withdrawal.Amount)
            .SumAsync(cancellationToken) ?? 0m;

        // Fund-dealing R25, R35, fund-pricing-errors R32: what a fund owes for redemptions and compensations is reserved on its
        // account until its payment is posted.
        if (account.ManagedFundId is int fundId)
        {
            reserved += await db.DealingSettlements.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ManagedFundId == fundId && row.Currency == currency
                              && row.Direction != DealingDirection.Applications && row.PaidAt == null)
                .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;

            // Fund-charges R26, R31: and what is being paid to the firm.
            reserved += await db.FundChargePayments.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ManagedFundId == fundId && row.Currency == currency
                              && row.Status == FundChargePaymentStatus.AwaitingPayment)
                .SumAsync(row => (decimal?)row.Amount, cancellationToken) ?? 0m;

            // Fund-tax R28, R35: and what it owes Inland Revenue, in its base currency.
            reserved += await db.FundTaxQuarters.IgnoreQueryFilters()
                .Where(row => row.TenantId == tenantId && row.ManagedFundId == fundId
                              && row.PaymentStatus == FundTaxPaymentStatus.Due && row.TaxPayable > 0m
                              && db.ManagedFunds.IgnoreQueryFilters().Any(fund => fund.Id == fundId && fund.BaseCurrency == currency))
                .SumAsync(row => row.TaxPayable, cancellationToken) ?? 0m;
        }

        var inFlight = await db.OutgoingPayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId
                          && row.ClientMoneyAccountId == account.Id
                          && row.Kind == OutgoingPaymentKind.Withdrawal
                          && (row.Status == OutgoingPaymentStatus.Accepted
                              || (row.Status == OutgoingPaymentStatus.Pending && row.Attempts > 0)))
            .GroupBy(_ => 1)
            .Select(group => new { Count = group.Count(), Amount = group.Sum(row => row.Amount) })
            .SingleOrDefaultAsync(cancellationToken);

        return new ReconciliationInputs
        {
            TenantId = tenantId,
            ClientMoneyAccountId = account.Id,
            Currency = currency,
            StatementBalance = cursor?.Balance,
            BalanceAt = cursor?.BalanceAt,
            OpeningBalance = cursor?.OpeningBalance,
            StatementLinesTotal = linesTotal,
            Lines = lines,
            CustodialCash = custodialCash,
            Ledger = ledger,
            InterestCredited = interestLegs.Where(leg => leg.Role == CashLegRole.Principal).Sum(leg => leg.Amount),
            InterestCreditedCount = interestTransactions.Count,
            TaxWithheld = interestLegs.Where(leg => leg.Role == CashLegRole.Tax).Sum(leg => leg.Amount)
                          + dividendTax.Sum(leg => leg.Amount),
            TaxWithheldCount = interestLegs.Where(leg => leg.Role == CashLegRole.Tax).Select(leg => leg.TransactionId).Distinct().Count()
                               + dividendTax.Select(leg => leg.TransactionId).Distinct().Count(),
            Dividends = dividends,
            UnsettledTrades = unsettled.Amount,
            UnsettledTradesCount = unsettled.Count,
            TradesNeedingAction = needingAction.Amount,
            TradesNeedingActionCount = needingAction.Count,
            TradeFees = fees.Amount,
            TradeFeesCount = fees.Count,
            AdvisoryFees = advisoryFeeLegs.Sum(leg => leg.Amount),
            AdvisoryFeesCount = advisoryFeeLegs.Select(leg => leg.TransactionId).Distinct().Count(),
            UnbookedFills = unbookedFills.Sum(fill => new SettlementFill(fill.Side, fill.Quantity, fill.Price).Cash),
            UnbookedFillsCount = unbookedFills.Count,
            OpenSettlementsCount = openSettlements.Count,
            OpenSettlementsAmount = openSettlements.Sum(),
            UnsettledUnitDeals = unsettledDeals.Amount,
            UnsettledUnitDealsCount = unsettledDeals.Count,
            OpenDealingSettlementsCount = openDealings.Count,
            OpenDealingSettlementsAmount = openDealings.Sum(),
            ReservedCash = reserved,
            PaymentsInFlightCount = inFlight?.Count ?? 0,
            PaymentsInFlightAmount = inFlight?.Amount ?? 0m,
            FeedLastSucceededAt = cursor?.LastSucceededAt,
            FeedLastFailedAt = cursor?.LastFailedAt,
            FeedLastFailure = cursor?.LastFailure
        };
    }

    /// <summary>A sum of legs with the Transactions it came from.</summary>
    private sealed class Bucket
    {
        private readonly HashSet<int> _transactions = [];

        public decimal Amount { get; private set; }

        public int Count => _transactions.Count;

        public void Add(int transactionId, decimal amount)
        {
            Amount += amount;
            _transactions.Add(transactionId);
        }
    }
}
