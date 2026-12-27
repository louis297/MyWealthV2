using Microsoft.Extensions.Logging;
using MyWealthV2.Application.AccountClosures;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.PricingErrors;

/// <summary>
/// Fund-pricing-errors R25 to R31: the compensation step of one fund and one pricing day whose price is published, after the
/// instructions of the day are dealt. Each line of an approved error that is owed something gets its remedy, in its own database
/// transaction under the lock on its Account; what the step does once for all of them runs in the transaction that ends the dealing of
/// the day. Called by the dealing step only. Reads ignore the tenant filter and name the Tenant themselves.
/// </summary>
internal sealed class ApplyPricingErrors(IApplicationDbContext db, TimeProvider time, ILogger logger)
{
    /// <summary>R25: the errors of the fund that are approved now, in <c>Id</c> order, with every line of them that waits for a remedy
    /// applied. A failure at a line rolls that line back and is thrown (R31); a later call goes on there.</summary>
    public async Task<IReadOnlyList<int>> ApplyLinesAsync(
        ManagedFund fund, UnitPrice price, IReadOnlyCollection<UnitPricingSettings> settings, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var errorIds = await db.PricingErrors.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == PricingErrorStatus.Approved)
            .OrderBy(row => row.Id)
            .Select(row => row.Id)
            .ToListAsync(cancellationToken);
        foreach (var errorId in errorIds)
        {
            var lines = await db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.PricingErrorId == errorId && row.Position == CompensationPosition.Disadvantaged && !row.BelowMinimum
                              && row.Remedy == null)
                .OrderBy(row => row.Id)
                .Select(row => new { row.Id, row.PublicId, row.AccountId })
                .ToListAsync(cancellationToken);
            foreach (var line in lines)
            {
                try
                {
                    await db.ExecuteInTransactionAsync(async token =>
                    {
                        db.ClearTrackedChanges();
                        await db.LockAccountAsync(line.AccountId, token);
                        await ApplyAsync(fund, price, settings, line.Id, token);
                        await db.SaveChangesAsync(token);
                    }, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    logger.LogError(
                        exception, "Compensation line {LineId} of a pricing error could not be applied for {Day}; the next run goes on there.",
                        line.PublicId, price.Date);
                    throw;
                }
            }
        }

        return errorIds;
    }

    /// <summary>R25, R33: each of the errors becomes applied on <paramref name="day"/>. Under the lock on the fund, in the database
    /// transaction that ends the dealing of the day.</summary>
    public async Task<int> MarkAppliedAsync(
        IReadOnlyCollection<int> errorIds, DateOnly day, int valuationRunId, CancellationToken cancellationToken)
    {
        var errors = await db.PricingErrors.IgnoreQueryFilters().Include(row => row.Lines)
            .Where(row => errorIds.Contains(row.Id) && row.Status == PricingErrorStatus.Approved)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken);
        errors.ForEach(error => error.MarkApplied(day, valuationRunId, time.GetUtcNow()));
        return errors.Count;
    }

    /// <summary>R26 to R29: the remedy of one line, decided with the Account locked.</summary>
    private async Task ApplyAsync(
        ManagedFund fund, UnitPrice price, IReadOnlyCollection<UnitPricingSettings> settings, int lineId, CancellationToken cancellationToken)
    {
        var line = await db.PricingErrorCompensationLines.IgnoreQueryFilters().Include(row => row.PricingError)
            .SingleAsync(row => row.Id == lineId, cancellationToken);
        if (!line.NeedsRemedy)
        {
            return;
        }

        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == line.AccountId && row.TenantId == fund.TenantId, cancellationToken);
        var unitId = await db.Instruments.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);
        var held = await db.Holdings.IgnoreQueryFilters()
            .Where(row => row.AccountId == account.Id && row.InstrumentId == unitId)
            .Select(row => (decimal?)row.Quantity)
            .SingleOrDefaultAsync(cancellationToken) ?? 0m;
        var canPost = account.Status == AccountStatus.Open && !await AccountClosing.IsClosingAsync(db, account.Id, cancellationToken);

        // R30: the platform time after the lock, and never the pricing day.
        var now = time.GetUtcNow();
        switch (PricingErrorRules.Remedy(held, line.Units!.Value, canPost))
        {
            case CompensationRemedy.Units:
                var issue = Transaction.PostUnitIssue(account, line, unitId, price.Date, price.Price!.Value, now);
                await PostAsync(issue, cancellationToken);
                await HoldingProjection.SyncAsync(db, fund.TenantId, account.Id, [unitId], cancellationToken, SystemActor.Name);
                var registered = await RegisterAsync(fund, account, line, price, settings, issue.Id, now, cancellationToken);
                line.ApplyUnits(issue.Id, registered.Id, now);
                break;
            case CompensationRemedy.Payment:
                var payment = Transaction.PostUnitCompensation(account, line, now);
                await PostAsync(payment, cancellationToken);
                line.ApplyPayment(payment.Id, now);
                break;
            default:
                line.MarkOutsidePlatform(now);
                break;
        }
    }

    private async Task PostAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        transaction.CreatedBy = SystemActor.Name;
        transaction.CashLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
        transaction.SecurityLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>R27: dated on the pricing day, whose price is the latest one. The units have the decimals of the settings of the last
    /// day of the error, also when a later row has fewer.</summary>
    private async Task<UnitRegisterLine> RegisterAsync(
        ManagedFund fund, Account account, PricingErrorCompensationLine line, UnitPrice price, IReadOnlyCollection<UnitPricingSettings> settings,
        int transactionId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.AccountId == account.Id)
            .ToListAsync(cancellationToken);
        var registered = UnitRegisterLine.Issue(
            fund, account, price.Date, line.Units!.Value, UnitPricingSettings.On(settings, line.PricingError.LastDay), price.Date, lines,
            UnitRegisterSource.ForCompensation(line.Id, transactionId), at);
        db.UnitRegisterLines.Add(registered);
        await db.SaveChangesAsync(cancellationToken);
        return registered;
    }
}
