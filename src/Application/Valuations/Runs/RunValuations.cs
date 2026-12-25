using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations.Runs;

/// <summary>
/// Valuation-run R2, R13 and closed-day-valuations R11: stores the run, then values every Account of the Tenant, any
/// status and either custody mode, in <c>Id</c> order through the through date; an External account only through the
/// close date of the Tenant. Then, fund-valuation R22, it values each managed fund of the Tenant, in <c>Id</c> order,
/// from what the first step stored. A failure on one account or fund is logged and does not stop the others.
/// Reads ignore the tenant filter and name the Tenant themselves. It reads local tables only.
/// </summary>
public class RunValuations(
    IApplicationDbContext db,
    IStoreAccountValuations store,
    IStoreFundValuations funds,
    TimeProvider time,
    ILogger<RunValuations> logger) : IRunValuations
{
    public async Task<ValuationRun> RunAsync(
        int tenantId,
        DateOnly throughDate,
        ValuationRunTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken)
    {
        // R4: no run stores a day after the last final day.
        var lastFinalDay = ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()));
        if (throughDate > lastFinalDay)
        {
            throw new InvalidOperationException(
                $"A valuation run cannot go through {throughDate:yyyy-MM-dd}; the last final day is {lastFinalDay:yyyy-MM-dd}.");
        }

        var run = ValuationRun.Start(tenantId, throughDate, trigger, ranByUserId, time.GetUtcNow());
        run.CreatedBy = SystemActor.Name;
        db.ValuationRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        var runId = run.Id;

        var accountIds = await db.Accounts.IgnoreQueryFilters()
            .Where(account => account.TenantId == tenantId)
            .OrderBy(account => account.Id)
            .Select(account => account.Id)
            .ToListAsync(cancellationToken);
        var processed = 0;
        var failed = 0;
        var days = 0;
        var incomplete = 0;
        foreach (var accountId in accountIds)
        {
            db.ClearTrackedChanges();
            var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == accountId, cancellationToken);
            var result = await store.ValueThroughAsync(account, throughDate, run, cancellationToken);
            if (!result.HadDays)
            {
                continue;
            }

            processed++;
            days += result.Valued;
            incomplete += result.Incomplete;
            if (result.Failure is { } failure)
            {
                failed++;
                // R12: logged with the account and the day; the next run starts the account at that day again.
                logger.LogError(failure,
                    "Valuation run {RunId} failed on account {AccountId} for {Day}; the next run starts the account there.",
                    run.PublicId, account.PublicId, result.FailedDay);
            }
        }

        var fundIds = await db.ManagedFunds.IgnoreQueryFilters()
            .Where(fund => fund.TenantId == tenantId)
            .OrderBy(fund => fund.Id)
            .Select(fund => fund.Id)
            .ToListAsync(cancellationToken);
        var fundsProcessed = 0;
        var fundsFailed = 0;
        var fundsWaiting = 0;
        var fundDays = 0;
        var fundDaysIncomplete = 0;
        foreach (var fundId in fundIds)
        {
            db.ClearTrackedChanges();
            var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(row => row.Id == fundId, cancellationToken);
            var result = await funds.ValueThroughAsync(fund, throughDate, run, cancellationToken);
            if (!result.HadDays)
            {
                continue;
            }

            fundsProcessed++;
            fundDays += result.Valued;
            fundDaysIncomplete += result.Incomplete;
            if (result.Failure is { } failure)
            {
                fundsFailed++;
                // Fund-valuation R21: the next run starts the fund at that day again.
                logger.LogError(failure,
                    "Valuation run {RunId} failed on managed fund {ManagedFundId} for {Day}; the next run starts the fund there.",
                    run.PublicId, fund.PublicId, result.FailedDay);
            }
            else if (result.WaitsAt is { } day)
            {
                fundsWaiting++;
                // Fund-valuation R16: not a failure; the account that has no stored valuation is counted or logged as its own.
                logger.LogWarning(
                    "Valuation run {RunId} left managed fund {ManagedFundId} waiting at {Day}: an account of it has no stored valuation of that day.",
                    run.PublicId, fund.PublicId, day);
            }
        }

        db.ClearTrackedChanges();
        var stored = await db.ValuationRuns.IgnoreQueryFilters().SingleAsync(row => row.Id == runId, cancellationToken);
        stored.Complete(
            new ValuationRunCounts(
                processed, failed, days, incomplete,
                fundsProcessed, fundsFailed, fundsWaiting, fundDays, fundDaysIncomplete,
                AccountsWaiting: 0, UnitPricesPublished: 0, UnitPricesHeld: 0),
            time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }
}
