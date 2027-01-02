using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>The one place instructions are dealt (docs/features/fund-dealing.md §7).</summary>
public interface IDealFundDay
{
    /// <summary>R13: takes the dealing step of the last day whose price is settled, when it is not done yet, and in it the
    /// compensation step (fund-pricing-errors R25) and the tax step (fund-tax R19), for the valuation run <paramref name="valuationRunId"/>. A failure stops
    /// the fund at that day and is returned, not thrown (R22).</summary>
    Task<DealtFundDay> DealAsync(int tenantId, int managedFundId, int valuationRunId, CancellationToken cancellationToken);
}

/// <summary>What <see cref="IDealFundDay.DealAsync"/> did: the instructions it dealt and rejected, the pricing errors it
/// applied, the tax lines it applied (fund-tax R26), and the day and the error it stopped at.</summary>
public sealed record DealtFundDay(
    int Dealt, int Rejected, int PricingErrorsApplied = 0, int TaxLinesApplied = 0, DateOnly? FailedDay = null, Exception? Failure = null)
{
    public static readonly DealtFundDay None = new(0, 0);
}

/// <summary>Fund-dealing R13 to R22: the instructions of a day whose price is published are dealt or rejected in <c>Id</c>
/// order, each in its own database transaction under the lock on its Account. Those of a day with no price move on. Then one
/// database transaction under the lock on the fund stores the settlements of the day and ends it. Reads ignore the tenant filter and name the Tenant
/// themselves.</summary>
public sealed class DealFundDay(
    IApplicationDbContext db, ICurrencyCatalog currencies, TimeProvider time, ILogger<DealFundDay> logger) : IDealFundDay
{
    private readonly ApplyPricingErrors _pricingErrors = new(db, time, logger);
    private readonly ApplyFundTax _tax = new(db, time, logger);

    public async Task<DealtFundDay> DealAsync(int tenantId, int managedFundId, int valuationRunId, CancellationToken cancellationToken)
    {
        db.ClearTrackedChanges();
        var fund = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == managedFundId && row.TenantId == tenantId, cancellationToken);
        if (!fund.WaitsForDealing || fund.PricedThrough is not { } day)
        {
            return DealtFundDay.None;
        }

        var (dealt, rejected, taxed) = (0, 0, 0);
        try
        {
            var price = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(
                    row => row.TenantId == tenantId && row.ManagedFundId == fund.Id && row.Date == day
                           && row.Status == UnitPriceStatus.Published,
                    cancellationToken);
            var settings = await db.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking()
                .Where(row => row.TenantId == tenantId && row.ManagedFundId == fund.Id)
                .ToListAsync(cancellationToken);
            IReadOnlyList<int> errorIds = [];
            IReadOnlyList<int> quarterIds = [];
            if (price is not null)
            {
                var terms = UnitPricingSettings.On(settings, day);
                foreach (var item in await WaitingAsync(fund, day, cancellationToken))
                {
                    switch (await DealAsync(fund, price, terms, item, cancellationToken))
                    {
                        case DealingInstructionStatus.Dealt:
                            dealt++;
                            break;
                        case DealingInstructionStatus.Rejected:
                            rejected++;
                            break;
                    }
                }

                errorIds = await _pricingErrors.ApplyLinesAsync(fund, price, settings, cancellationToken);
                quarterIds = await _tax.ApplyLinesAsync(fund, price, terms, MoneyDecimals(fund), () => taxed++, cancellationToken);
            }

            var applied = await EndDayAsync(fund, day, price?.Price, settings, errorIds, quarterIds, valuationRunId, cancellationToken);
            return new DealtFundDay(dealt, rejected, applied, taxed);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new DealtFundDay(dealt, rejected, TaxLinesApplied: taxed, FailedDay: day, Failure: exception);
        }
        finally
        {
            db.ClearTrackedChanges();
        }
    }

    /// <summary>R13: the instructions that wait for the price of <paramref name="day"/>, in the order they were entered. One of
    /// an earlier day is among them only when that day passed with no price.</summary>
    private Task<List<WaitingInstruction>> WaitingAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken) =>
        Waiting(fund, day).AsNoTracking().OrderBy(row => row.Id)
            .Select(row => new WaitingInstruction(row.Id, row.PublicId, row.AccountId))
            .ToListAsync(cancellationToken);

    private IQueryable<DealingInstruction> Waiting(ManagedFund fund, DateOnly day) =>
        db.DealingInstructions.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id
                          && row.Status == DealingInstructionStatus.Waiting && row.PricingDay <= day);

    /// <summary>R15 to R17, R20, R22: one instruction, dealt or rejected; none when it no longer waits.</summary>
    private async Task<DealingInstructionStatus?> DealAsync(
        ManagedFund fund, UnitPrice price, UnitPricingSettings terms, WaitingInstruction item, CancellationToken cancellationToken)
    {
        DealingInstructionStatus? result = null;
        try
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                db.ClearTrackedChanges();
                result = null;
                await db.LockAccountAsync(item.AccountId, token);
                var instruction = await db.DealingInstructions.IgnoreQueryFilters().SingleAsync(row => row.Id == item.Id, token);
                if (instruction.Status != DealingInstructionStatus.Waiting)
                {
                    return;
                }

                if (instruction.PricingDay < price.Date)
                {
                    instruction.MoveTo(price.Date);
                }

                await DealAsync(fund, instruction, price, terms, token);
                await db.SaveChangesAsync(token);
                result = instruction.Status;
            }, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception, "Dealing instruction {InstructionId} could not be dealt for {Day}; the next run goes on there.", item.PublicId, price.Date);
            throw;
        }

        return result;
    }

    private async Task DealAsync(
        ManagedFund fund, DealingInstruction instruction, UnitPrice price, UnitPricingSettings terms, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(row => row.Id == instruction.AccountId && row.TenantId == fund.TenantId, cancellationToken);
        var unitId = await db.Instruments.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id)
            .Select(row => row.Id)
            .SingleAsync(cancellationToken);
        var holding = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountId == account.Id && row.InstrumentId == unitId, cancellationToken);
        var currency = fund.BaseCurrency.Trim();
        if (instruction.WorkOut(price, terms, holding?.Quantity ?? 0m, MoneyDecimals(fund)) is not { } deal)
        {
            instruction.Reject(DealingRejectedReason.NoUnits);
            return;
        }

        // R20: the platform time after the lock, and never the pricing day.
        var now = time.GetUtcNow();
        var dealing = new UnitDealing(fund.Id, price.Date, deal.Price, deal.Units);
        var source = TransactionSource.DealingInstruction(instruction.PublicId);
        var isApplication = instruction.Kind == DealingInstructionKind.Application;
        var transaction = isApplication
            ? Transaction.PostUnitIssue(
                fund.TenantId, account.Id, currency, unitId, dealing, deal.Amount, now, source,
                await TransactionCash.SumAsync(db, account.Id, cancellationToken))
            : Transaction.PostUnitCancellation(
                fund.TenantId, account.Id, currency, unitId, dealing, deal.Amount, now, source, holding!.Quantity, holding.CostAmount);
        transaction.CreatedBy = SystemActor.Name;
        transaction.CashLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
        transaction.SecurityLegs.ForEach(leg => leg.CreatedBy = SystemActor.Name);
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
        await HoldingProjection.SyncAsync(db, fund.TenantId, account.Id, [unitId], cancellationToken, SystemActor.Name);

        var line = await RegisterAsync(fund, account, instruction, deal, terms, transaction.Id, now, cancellationToken);
        db.UnitRegisterLines.Add(line);
        await db.SaveChangesAsync(cancellationToken);
        instruction.MarkDealt(deal, transaction.Id, line.Id, now);
    }

    /// <summary>The decimal places of the base currency.</summary>
    private int MoneyDecimals(ManagedFund fund) =>
        currencies.TryGet(fund.BaseCurrency.Trim())?.DecimalPlaces
        ?? throw new InvalidOperationException($"Currency {fund.BaseCurrency.Trim()} is not in the catalog.");

    /// <summary>R19: the line of the deal, dated on the pricing day.</summary>
    private async Task<UnitRegisterLine> RegisterAsync(
        ManagedFund fund,
        Account account,
        DealingInstruction instruction,
        UnitDeal deal,
        UnitPricingSettings terms,
        int transactionId,
        DateTimeOffset at,
        CancellationToken cancellationToken)
    {
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.AccountId == account.Id)
            .ToListAsync(cancellationToken);
        var isApplication = instruction.Kind == DealingInstructionKind.Application;
        var source = new UnitRegisterSource(
            isApplication ? UnitRegisterLineReason.Application : UnitRegisterLineReason.Redemption, instruction.Id, transactionId)
        {
            RequestedUnits = instruction.RequestedUnits
        };

        // The price of the pricing day is the latest one: the next day is not valued before this one is dealt (R13).
        return isApplication
            ? UnitRegisterLine.Issue(fund, account, instruction.PricingDay, deal.Units, terms, instruction.PricingDay, lines, source, at)
            : UnitRegisterLine.Cancel(fund, account, instruction.PricingDay, deal.Units, terms, instruction.PricingDay, lines, source, at);
    }

    /// <summary>R13, R18, R23: under the lock on the fund, stores the settlements of what was dealt, or moves on what waited for a
    /// day with no <paramref name="price"/>, and marks the day as dealt. The pricing errors whose lines were applied become applied with
    /// it, and are counted (fund-pricing-errors R25), and so do the tax quarters (fund-tax R24).</summary>
    private async Task<int> EndDayAsync(
        ManagedFund fund, DateOnly day, decimal? price, IReadOnlyCollection<UnitPricingSettings> settings, IReadOnlyList<int> errorIds,
        IReadOnlyList<int> quarterIds, int valuationRunId, CancellationToken cancellationToken)
    {
        var applied = 0;
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();
            applied = 0;
            await db.LockManagedFundAsync(fund.Id, token);
            var locked = await db.ManagedFunds.IgnoreQueryFilters()
                .SingleAsync(row => row.Id == fund.Id && row.TenantId == fund.TenantId, token);
            if (!locked.WaitsForDealing || locked.PricedThrough != day)
            {
                return;
            }

            if (price is { } published)
            {
                await DealingSettlementPayments.StoreAsync(db, locked, day, token);
                applied = await _pricingErrors.MarkAppliedAsync(errorIds, day, valuationRunId, token);
                await _tax.MarkAppliedAsync(quarterIds, day, published, valuationRunId, token);
            }
            else
            {
                var next = DealingRules.NextPricingDay(day, settings);
                foreach (var instruction in await Waiting(fund, day).ToListAsync(token))
                {
                    instruction.MoveTo(next);
                }
            }

            locked.MarkDealt(day);
            await db.SaveChangesAsync(token);
        }, cancellationToken);
        return applied;
    }

    private sealed record WaitingInstruction(int Id, Guid PublicId, int AccountId);
}
