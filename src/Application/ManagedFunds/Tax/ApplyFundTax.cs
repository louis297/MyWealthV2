using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>
/// Fund-tax R19 to R26: the tax step of one fund and one pricing day whose price is published, after the instructions of the day are
/// dealt and its compensations are applied. Each line of a ready quarter gets its outcome in its own database transaction under the lock
/// on its Account; the quarter becomes applied in the transaction that ends the dealing of the day. Called by the dealing step only. Reads
/// ignore the tenant filter and name the Tenant themselves.
/// </summary>
internal sealed class ApplyFundTax(IApplicationDbContext db, TimeProvider time, ILogger logger)
{
    /// <summary>R19: the quarters of the fund that are ready now, in the order of their last day, with every line of them that has no
    /// outcome applied. A failure at a line rolls that line back and is thrown after <paramref name="applied"/> heard of those before it
    /// (R26); a later call goes on there.</summary>
    public async Task<IReadOnlyList<int>> ApplyLinesAsync(
        ManagedFund fund, UnitPrice price, UnitPricingSettings terms, int moneyDecimals, Action applied, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var quarterIds = await db.FundTaxQuarters.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == FundTaxQuarterStatus.Ready)
            .OrderBy(row => row.To)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        foreach (var quarterId in quarterIds)
        {
            var lines = await db.FundTaxLines.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.FundTaxQuarterId == quarterId && row.Outcome == null)
                .OrderBy(row => row.Id)
                .Select(row => new { row.Id, row.PublicId, row.AccountId })
                .ToListAsync(cancellationToken);
            foreach (var line in lines)
            {
                var isApplied = false;
                try
                {
                    await db.ExecuteInTransactionAsync(async token =>
                    {
                        db.ClearTrackedChanges();
                        await db.LockAccountAsync(line.AccountId, token);
                        isApplied = await ApplyAsync(fund, price, terms, moneyDecimals, line.Id, token);
                        await db.SaveChangesAsync(token);
                    }, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(
                        exception, "Tax line {LineId} of a managed fund could not be applied for {Day}; the next run goes on there.",
                        line.PublicId, price.Date);
                    throw;
                }

                if (isApplied)
                {
                    applied();
                }
            }
        }

        return quarterIds;
    }

    /// <summary>R24: each of the quarters becomes applied on the day of <paramref name="price"/>. Under the lock on the fund, in the
    /// database transaction that ends the dealing of the day.</summary>
    public async Task MarkAppliedAsync(
        IReadOnlyCollection<int> quarterIds, DateOnly day, decimal price, int valuationRunId, CancellationToken cancellationToken)
    {
        var quarters = await db.FundTaxQuarters.IgnoreQueryFilters().Include(row => row.Lines)
            .Where(row => quarterIds.Contains(row.Id) && row.Status == FundTaxQuarterStatus.Ready)
            .OrderBy(row => row.To)
            .ToListAsync(cancellationToken);
        quarters.ForEach(quarter => quarter.MarkApplied(day, price, valuationRunId, time.GetUtcNow()));
    }

    /// <summary>R20 to R23: the outcome of one line, decided with the Account locked, and what it moves; <c>false</c> when it has one
    /// already.</summary>
    private async Task<bool> ApplyAsync(
        ManagedFund fund, UnitPrice price, UnitPricingSettings terms, int moneyDecimals, int lineId, CancellationToken cancellationToken)
    {
        var line = await db.FundTaxLines.IgnoreQueryFilters().Include(row => row.FundTaxQuarter).SingleAsync(row => row.Id == lineId, cancellationToken);
        if (line.Outcome is not null)
        {
            return false;
        }

        var unitId = await db.Instruments.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);
        var holding = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountId == line.AccountId && row.InstrumentId == unitId, cancellationToken);
        var (held, published) = (holding?.Quantity ?? 0m, price.Price!.Value);
        var decision = line.Decide(held, published, terms.UnitDecimals, moneyDecimals);

        // R23: the platform time after the lock, and never the pricing day.
        var now = time.GetUtcNow();
        int? transactionId = null;
        if (decision.Units > 0m)
        {
            var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == line.AccountId && row.TenantId == fund.TenantId, cancellationToken);
            var transaction = decision.Outcome == FundTaxLineOutcome.UnitsIssued
                ? Transaction.PostUnitIssue(account, line, unitId, price.Date, published, decision.Units, now)
                : Transaction.PostUnitCancellation(
                    account, line, unitId, price.Date, published, decision.Units, now, held, holding!.CostAmount);
            transaction.CreatedBy = SystemActor.Name;
            transaction.SecurityLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync(cancellationToken);
            await HoldingProjection.SyncAsync(db, fund.TenantId, account.Id, [unitId], cancellationToken, SystemActor.Name);
            await RegisterAsync(fund, account, line, decision, terms, price.Date, transaction.Id, now, cancellationToken);
            transactionId = transaction.Id;
        }

        line.Apply(held, published, terms.UnitDecimals, moneyDecimals, transactionId, now);
        return true;
    }

    /// <summary>R23: the line of the register, dated on the pricing day, whose price is the latest one.</summary>
    private async Task RegisterAsync(
        ManagedFund fund, Account account, FundTaxLine line, FundTaxDecision decision, UnitPricingSettings terms, DateOnly day, int transactionId,
        DateTimeOffset at, CancellationToken cancellationToken)
    {
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.AccountId == account.Id)
            .ToListAsync(cancellationToken);
        db.UnitRegisterLines.Add(decision.Outcome == FundTaxLineOutcome.UnitsIssued
            ? UnitRegisterLine.Issue(
                fund, account, day, decision.Units, terms, day, lines, UnitRegisterSource.ForTaxCredit(line.Id, transactionId), at)
            : UnitRegisterLine.Cancel(
                fund, account, day, decision.Units, terms, day, lines, UnitRegisterSource.ForTax(line.Id, transactionId), at));
    }
}
