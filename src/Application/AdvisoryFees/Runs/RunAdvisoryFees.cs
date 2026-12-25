using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>
/// Advisory-fee-accrual R18, R20, R21: stores the run, then accrues every Custodial account of the Tenant that is Open
/// and not closing, in <c>Id</c> order, through the through date, each in its own database transaction under the
/// Account lock (<see cref="IAccountAdvisoryFee"/>). A disabled Tenant or Customer does not stop it. A failure on one
/// account is logged and does not stop the others. Reads ignore the tenant filter and name the Tenant themselves; it
/// reads local tables only.
/// </summary>
public class RunAdvisoryFees(
    IApplicationDbContext db,
    IAccountAdvisoryFee accountAdvisoryFee,
    TimeProvider time,
    ILogger<RunAdvisoryFees> logger) : IRunAdvisoryFees
{
    public async Task<AdvisoryFeeRun> RunAsync(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger,
        int? ranByUserId,
        CancellationToken cancellationToken)
    {
        // R22, R23: an advisory fee is accrued only for a day whose valuation can be stored.
        var lastFinalDay = ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()));
        if (throughDate > lastFinalDay)
        {
            throw new InvalidOperationException(
                $"An advisory fee run cannot go through {throughDate:yyyy-MM-dd}; the last final day is {lastFinalDay:yyyy-MM-dd}.");
        }

        var run = AdvisoryFeeRun.Start(tenantId, throughDate, trigger, ranByUserId, time.GetUtcNow());
        run.CreatedBy = SystemActor.Name;
        db.AdvisoryFeeRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        var runId = run.Id;

        var accountIds = await EligibleAccounts(tenantId)
            .OrderBy(account => account.Id)
            .Select(account => account.Id)
            .ToListAsync(cancellationToken);
        var processed = 0;
        var failed = 0;
        var days = 0;
        var incomplete = 0;
        var charges = 0;
        var collections = 0;
        foreach (var accountId in accountIds)
        {
            db.ClearTrackedChanges();
            var account = await EligibleAccounts(tenantId).AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == accountId, cancellationToken);
            if (account is null)
            {
                continue;
            }

            var result = await accountAdvisoryFee.AccrueThroughAsync(account, throughDate, run, cancellationToken);
            // Advisory-fee-collection R23: an account bills and collects also on a run that accrues no day for it.
            charges += result.ChargesCreated;
            collections += result.CollectionsPosted;
            if (!result.HadDays)
            {
                continue;
            }

            processed++;
            days += result.Accrued;
            incomplete += result.Incomplete;
            if (result.Failure is { } failure)
            {
                failed++;
                // R20: logged with the account; the next run starts the account where its accrued-through date stands.
                logger.LogError(failure,
                    "Advisory fee run {RunId} failed on account {AccountId} at {Day}; the next run starts the account there.",
                    run.PublicId, account.PublicId, result.FailedDay);
            }
        }

        db.ClearTrackedChanges();
        var stored = await db.AdvisoryFeeRuns.IgnoreQueryFilters().SingleAsync(row => row.Id == runId, cancellationToken);
        stored.Complete(processed, failed, days, incomplete, time.GetUtcNow(), charges, collections);
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    /// <summary>R18: the Custodial accounts of Customers of the Tenant that are Open and not closing (account-closure R11);
    /// a fund account pays no advisory fee (managed-funds R35).</summary>
    private IQueryable<Account> EligibleAccounts(int tenantId) =>
        db.Accounts.IgnoreQueryFilters().CustodialOfCustomers().Where(account => account.TenantId == tenantId
            && account.Status == AccountStatus.Open
            && !db.AccountClosures.IgnoreQueryFilters().Any(closure =>
                closure.AccountId == account.Id && closure.Status == AccountClosureStatus.InProgress));
}
