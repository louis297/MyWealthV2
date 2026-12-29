using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Valuations.Runs;

/// <summary>
/// Valuation-run R2, R13, closed-day-valuations R11 and fund-units R34: stores the run, then takes three steps, each in
/// <c>Id</c> order through the through date. First every fund account of the Tenant; then every managed fund, valued from
/// what the first step stored and, when it has a unit, priced and dealt in (fund-dealing R13), and after that has paid its
/// management fee (fund-charges R24) and has its income worked out (fund-income R26) and attributed to its unit holders (fund-tax
/// R36), and last has its limits checked (fund-limits R13); then every other Account of the Tenant,
/// any status and either custody mode, an External account only through the close date of the Tenant. So an Account that
/// holds units is valued with the price of the day. A failure on one account or fund is logged and does not stop the others. Reads ignore the
/// tenant filter and name the Tenant themselves. It reads local tables only.
/// </summary>
public class RunValuations(
    IApplicationDbContext db,
    IStoreAccountValuations store,
    IStoreFundValuations funds,
    IPayManagementFees fees,
    IWorkOutFundIncome incomes,
    IAttributeFundIncome attributions,
    ICheckFundLimits limits,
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

        var accounts = await db.Accounts.IgnoreQueryFilters()
            .Where(account => account.TenantId == tenantId)
            .OrderBy(account => account.Id)
            .Select(account => new { account.Id, OfAFund = account.ManagedFundId != null })
            .ToListAsync(cancellationToken);
        var counts = new ValuationRunCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        foreach (var account in accounts.Where(row => row.OfAFund))
        {
            counts = await ValueAccountAsync(account.Id, throughDate, run, counts, cancellationToken);
        }

        var fundIds = await db.ManagedFunds.IgnoreQueryFilters()
            .Where(fund => fund.TenantId == tenantId)
            .OrderBy(fund => fund.Id)
            .Select(fund => fund.Id)
            .ToListAsync(cancellationToken);
        foreach (var fundId in fundIds)
        {
            counts = await ValueFundAsync(fundId, throughDate, run, counts, cancellationToken);
        }

        foreach (var account in accounts.Where(row => !row.OfAFund))
        {
            counts = await ValueAccountAsync(account.Id, throughDate, run, counts, cancellationToken);
        }

        db.ClearTrackedChanges();
        var stored = await db.ValuationRuns.IgnoreQueryFilters().SingleAsync(row => row.Id == runId, cancellationToken);
        stored.Complete(counts, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return stored;
    }

    /// <summary>One Account through the through date; returns <paramref name="counts"/> with what it adds.</summary>
    private async Task<ValuationRunCounts> ValueAccountAsync(
        int accountId, DateOnly throughDate, ValuationRun run, ValuationRunCounts counts, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == accountId, cancellationToken);
        var result = await store.ValueThroughAsync(account, throughDate, run, cancellationToken);
        if (!result.HadDays)
        {
            return counts;
        }

        if (result.Failure is { } failure)
        {
            // R12: logged with the account and the day; the next run starts the account at that day again.
            logger.LogError(failure,
                "Valuation run {RunId} failed on account {AccountId} for {Day}; the next run starts the account there.",
                run.PublicId, account.PublicId, result.FailedDay);
        }
        else if (result.WaitsAt is { } day)
        {
            // Fund-units R36: not a failure; the fund whose price is not settled is counted or logged as its own.
            logger.LogInformation(
                "Valuation run {RunId} left account {AccountId} waiting at {Day}: it holds a unit whose price of that day is not settled.",
                run.PublicId, account.PublicId, day);
        }

        return counts with
        {
            AccountsProcessed = counts.AccountsProcessed + 1,
            AccountsFailed = counts.AccountsFailed + (result.Failure is null ? 0 : 1),
            AccountsWaiting = counts.AccountsWaiting + (result.WaitsAt is null ? 0 : 1),
            DaysValued = counts.DaysValued + result.Valued,
            DaysIncomplete = counts.DaysIncomplete + result.Incomplete
        };
    }

    /// <summary>One managed fund through the through date; returns <paramref name="counts"/> with what it adds.</summary>
    private async Task<ValuationRunCounts> ValueFundAsync(
        int fundId, DateOnly throughDate, ValuationRun run, ValuationRunCounts counts, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == fundId, cancellationToken);
        var result = await funds.ValueThroughAsync(fund, throughDate, run, cancellationToken);
        var (paid, paymentFailed) = await PayFeesAsync(fund, run, cancellationToken);
        var income = await WorkOutIncomeAsync(fund, run, cancellationToken);
        var attributed = await AttributeAsync(fund, run, cancellationToken);
        var checkedDays = await CheckLimitsAsync(fund, run, cancellationToken);
        var laterStepFailed = paymentFailed || income.Failure is not null || attributed.Failure is not null || checkedDays.Failure is not null;
        counts = counts with
        {
            FundChargePayments = counts.FundChargePayments + (paid ? 1 : 0),
            FundIncomeDays = counts.FundIncomeDays + income.Stored,
            FundIncomeDaysIncomplete = counts.FundIncomeDaysIncomplete + income.Incomplete,
            FundsIncomeWaiting = counts.FundsIncomeWaiting + (income.WaitsAt is null ? 0 : 1),
            FundAttributionDays = counts.FundAttributionDays + attributed.Days,
            FundTaxQuartersWorkedOut = counts.FundTaxQuartersWorkedOut + (attributed.Quarter is null ? 0 : 1),
            FundTaxQuartersHeld = counts.FundTaxQuartersHeld + (attributed.Quarter == FundTaxQuarterStatus.Held ? 1 : 0),
            FundLimitChecks = counts.FundLimitChecks + checkedDays.Checks,
            FundLimitBreachesOpened = counts.FundLimitBreachesOpened + checkedDays.Opened,
            FundLimitBreachesEnded = counts.FundLimitBreachesEnded + checkedDays.Ended
        };
        if (!result.HadDays)
        {
            // Fund-charges R24, fund-income R25, fund-tax R26, fund-limits R13: a fund whose payment step, whose income, whose attribution or
            // whose check of the limits failed is processed, also when it had no day. One whose income was stored and that had no day is not (fund-income R26).
            return laterStepFailed ? counts with { FundsProcessed = counts.FundsProcessed + 1, FundsFailed = counts.FundsFailed + 1 } : counts;
        }

        if (result.Failure is { } failure)
        {
            // Fund-valuation R21: the next run starts the fund at that day again.
            logger.LogError(failure,
                "Valuation run {RunId} failed on managed fund {ManagedFundId} for {Day}; the next run starts the fund there.",
                run.PublicId, fund.PublicId, result.FailedDay);
        }
        else if (result.WaitsAt is { } day)
        {
            // Fund-valuation R16, fund-units R35: not a failure; an account that has no stored valuation is counted or logged as
            // its own, and a held price waits for a person.
            logger.LogWarning(
                "Valuation run {RunId} left managed fund {ManagedFundId} waiting at {Day}: {Cause}.",
                run.PublicId, fund.PublicId, day,
                result.PriceIsHeld ? "the unit price of the day before is held" : "an account of it has no stored valuation of that day");
        }

        return counts with
        {
            FundsProcessed = counts.FundsProcessed + 1,
            FundsFailed = counts.FundsFailed + (result.Failure is null && !laterStepFailed ? 0 : 1),
            FundsWaiting = counts.FundsWaiting + (result.WaitsAt is null || laterStepFailed ? 0 : 1),
            FundDaysValued = counts.FundDaysValued + result.Valued,
            FundDaysIncomplete = counts.FundDaysIncomplete + result.Incomplete,
            UnitPricesPublished = counts.UnitPricesPublished + result.PricesPublished,
            UnitPricesHeld = counts.UnitPricesHeld + result.PricesHeld,
            InstructionsDealt = counts.InstructionsDealt + result.InstructionsDealt,
            InstructionsRejected = counts.InstructionsRejected + result.InstructionsRejected,
            PricingErrorsApplied = counts.PricingErrorsApplied + result.PricingErrorsApplied,
            FundTaxLinesApplied = counts.FundTaxLinesApplied + result.TaxLinesApplied
        };
    }

    /// <summary>Fund-charges R24: the payment step of one fund, whatever became of its days.</summary>
    private async Task<(bool Paid, bool Failed)> PayFeesAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        try
        {
            return (await fees.PayAsync(fund, run, cancellationToken), false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception,
                "Valuation run {RunId} failed to store the payment of the management fee of managed fund {ManagedFundId}; the next run does it again.",
                run.PublicId, fund.PublicId);
            return (false, true);
        }
    }

    /// <summary>Fund-income R26: the income of one fund through its valued-through date, whatever became of its days.</summary>
    private async Task<FundIncomeDays> WorkOutIncomeAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var result = await incomes.WorkOutAsync(fund, run, cancellationToken);
        if (result.Failure is { } failure)
        {
            // Fund-income R25: the next run starts the income of the fund at that day again.
            logger.LogError(failure,
                "Valuation run {RunId} failed to work out the income of managed fund {ManagedFundId} for {Day}; the next run starts its income there.",
                run.PublicId, fund.PublicId, result.FailedDay);
        }
        else if (result.WaitsAt is { } day)
        {
            // Fund-income R21: not a failure; a person classifies the Instruments, and the next run takes the fund up at that day.
            logger.LogWarning(
                "Valuation run {RunId} left the income of managed fund {ManagedFundId} waiting at {Day}: no FIF treatment is stated for {InstrumentIds}.",
                run.PublicId, fund.PublicId, day, result.WaitsFor);
        }

        return result;
    }

    /// <summary>Fund-tax R36: the attribution step of one fund, whatever became of its days.</summary>
    private async Task<FundAttributionResult> AttributeAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var result = await attributions.AttributeAsync(fund, run, cancellationToken);
        if (result is { Failure: { } attribution, FailedDay: { } day })
        {
            // Fund-tax R26: the next run goes on where this one failed.
            logger.LogError(attribution,
                "Valuation run {RunId} failed to attribute the income of managed fund {ManagedFundId} for {Day}; the next run goes on there.",
                run.PublicId, fund.PublicId, day);
        }
        else if (result.Failure is { } failure)
        {
            logger.LogError(failure,
                "Valuation run {RunId} failed to work out the tax of a quarter of managed fund {ManagedFundId}; the next run does it again.",
                run.PublicId, fund.PublicId);
        }
        else if (result.Quarter == FundTaxQuarterStatus.Held)
        {
            // Fund-tax R18: not a failure; a person releases it.
            logger.LogWarning(
                "Valuation run {RunId} holds the tax of a quarter of managed fund {ManagedFundId}: the income of a day of it is not complete.",
                run.PublicId, fund.PublicId);
        }

        return result;
    }

    /// <summary>Fund-limits R13: the limits of one fund through the last day it is dealt for, whatever became of its other steps.</summary>
    private async Task<FundLimitDays> CheckLimitsAsync(ManagedFund fund, ValuationRun run, CancellationToken cancellationToken)
    {
        var result = await limits.CheckAsync(fund, run, cancellationToken);
        if (result.Failure is { } failure)
        {
            logger.LogError(failure,
                "Valuation run {RunId} failed to check the limits of managed fund {ManagedFundId} for {Day}; the next run goes on there.",
                run.PublicId, fund.PublicId, result.FailedDay);
        }

        return result;
    }
}
