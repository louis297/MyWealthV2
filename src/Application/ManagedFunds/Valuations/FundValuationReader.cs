using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Valuations;

/// <summary>Fund valuation R1, R19, R26: the fund a caller may read, and a stored fund valuation with what each line shows
/// of the row it names.</summary>
internal static class FundValuationReader
{
    /// <summary>R1: the fund of the caller's Tenant, or of any Tenant for a SystemAdmin; else 404.</summary>
    public static async Task<ManagedFund> FindFundAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid fundId, CancellationToken cancellationToken)
    {
        var readsEveryTenant = currentUser.Role == UserRole.SystemAdmin;
        var tenantId = currentUser.TenantId;
        return await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                   .SingleOrDefaultAsync(fund => fund.PublicId == fundId && (readsEveryTenant || fund.TenantId == tenantId), cancellationToken)
               ?? throw new NotFoundException("Managed fund", fundId);
    }

    /// <summary>R19, R26: a stored fund valuation with its lines.</summary>
    public static async Task<FundValuationDto> ItemAsync(
        IApplicationDbContext db, ManagedFund fund, FundValuation stored, CancellationToken cancellationToken)
    {
        var lines = (await LinesAsync(db, fund, stored.Date, stored.Lines, cancellationToken)).Select(row => row.Item).ToList();
        var runId = await db.ValuationRuns.IgnoreQueryFilters().Where(run => run.Id == stored.ValuationRunId)
            .Select(run => run.PublicId).SingleAsync(cancellationToken);
        return new FundValuationDto(
            fund.PublicId, stored.Date, stored.BaseCurrency, stored.Assets, stored.Liabilities, stored.NetAssetValue,
            stored.Complete, stored.IncompleteLines, lines, runId, stored.ValuedAt);
    }

    /// <summary>R26: assets before liabilities, then the <c>Account</c> lines by currency, then the
    /// <c>DividendReceivable</c> lines by symbol and corporate action. The lines of dealing settlements are by pricing day
    /// (fund-dealing R45), and those of the charges come last, the expenses by name, each with what it had accrued and what was
    /// paid of it by the end of the day (fund-charges R40).</summary>
    public static async Task<List<(FundValuationLine Line, FundValuationLineDto Item)>> LinesAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, IReadOnlyCollection<FundValuationLine> lines, CancellationToken cancellationToken)
    {
        var accountIds = lines.Where(line => line.AccountId != null).Select(line => line.AccountId!.Value).Distinct().ToList();
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => account.TenantId == fund.TenantId && accountIds.Contains(account.Id))
            .Select(account => new { account.Id, account.PublicId, account.Name })
            .ToDictionaryAsync(account => account.Id, cancellationToken);
        var valuationIds = lines.Where(line => line.StoredValuationId != null).Select(line => line.StoredValuationId!.Value).ToList();
        var valuations = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && valuationIds.Contains(row.Id))
            .Select(row => new { row.Id, row.Cash, row.HoldingsValue, row.Complete, row.UnvaluedCount })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var entitlementIds = lines.Where(line => line.CorporateActionEntitlementId != null)
            .Select(line => line.CorporateActionEntitlementId!.Value).ToList();
        var dividends = await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters().AsNoTracking()
                join action in db.CorporateActions.IgnoreQueryFilters().AsNoTracking() on entitlement.CorporateActionId equals action.Id
                join instrument in db.Instruments.IgnoreQueryFilters() on action.InstrumentId equals instrument.Id
                where entitlement.TenantId == fund.TenantId && entitlementIds.Contains(entitlement.Id)
                select new
                {
                    entitlement.Id,
                    entitlement.GrossAmount,
                    entitlement.ForeignTax,
                    Action = action,
                    InstrumentId = instrument.PublicId,
                    instrument.Symbol,
                    instrument.Name
                })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var settlementIds = lines.Where(line => line.DealingSettlementId != null).Select(line => line.DealingSettlementId!.Value).ToList();
        var settlements = await db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && settlementIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.PricingDay, row.Direction })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var errorIds = lines.Where(line => line.PricingErrorId != null).Select(line => line.PricingErrorId!.Value).ToList();
        var errors = await db.PricingErrors.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && errorIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);
        var quarterIds = lines.Where(line => line.FundTaxQuarterId != null).Select(line => line.FundTaxQuarterId!.Value).ToList();
        var quarters = await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && quarterIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.TaxYear, row.Quarter })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var expenseIds = lines.Where(line => line.FundExpenseId != null).Select(line => line.FundExpenseId!.Value).ToList();
        var expenses = await db.FundExpenses.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && expenseIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Name })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var charges = lines.Any(line => IsCharge(line.Kind))
            ? await FundChargeSums.ThroughAsync(db, fund, day, cancellationToken)
            : null;
        return lines
            .Select(line =>
            {
                var account = line.AccountId is { } accountId ? accounts[accountId] : null;
                var valuation = line.StoredValuationId is { } valuationId ? valuations[valuationId] : null;
                var dividend = line.CorporateActionEntitlementId is { } entitlementId ? dividends[entitlementId] : null;
                var settlement = line.DealingSettlementId is { } settlementId ? settlements[settlementId] : null;
                var quarter = line.FundTaxQuarterId is { } quarterId ? quarters[quarterId] : null;
                var expense = line.FundExpenseId is { } expenseId ? expenses[expenseId] : null;
                var charge = IsCharge(line.Kind) ? charges!.Of(line.FundExpenseId) : (FundChargeSum?)null;
                return (Line: line, Item: new FundValuationLineDto
                {
                    Kind = line.Kind.ToString(),
                    Side = line.Side.ToString(),
                    AccountId = account?.PublicId,
                    AccountName = account?.Name,
                    CorporateActionId = dividend?.Action.PublicId,
                    InstrumentId = dividend?.InstrumentId,
                    Symbol = dividend?.Symbol,
                    Name = dividend?.Name,
                    ExDay = dividend is null ? null : FundValuationRules.ExDay(dividend.Action),
                    DealingSettlementId = settlement?.PublicId,
                    PricingDay = settlement?.PricingDay,
                    Direction = settlement?.Direction.ToString(),
                    PricingErrorId = line.PricingErrorId is { } errorId ? errors[errorId] : null,
                    FundTaxQuarterId = quarter?.PublicId,
                    TaxYear = quarter?.TaxYear,
                    Quarter = quarter?.Quarter,
                    Currency = line.Currency,
                    GrossAmount = dividend?.GrossAmount,
                    ForeignTax = dividend?.ForeignTax,
                    Amount = line.Amount,
                    Cash = valuation?.Cash,
                    HoldingsValue = valuation?.HoldingsValue,
                    ValuationComplete = valuation?.Complete,
                    UnvaluedCount = valuation?.UnvaluedCount,
                    Status = line.Status.ToString(),
                    Fx = line.FxRate is { } rate ? new AccountValuationFxDto(rate, line.FxDate!.Value, line.FxSource!) : null,
                    Value = line.Value,
                    Accrued = charge?.Accrued,
                    Paid = charge?.Paid,
                    FundExpenseId = expense?.PublicId,
                    FundExpenseName = expense?.Name
                });
            })
            .OrderBy(row => row.Line.Side)
            .ThenBy(row => row.Line.Kind)
            .ThenBy(row => row.Line.Kind == FundValuationLineKind.Account ? row.Item.Currency : row.Item.Symbol, StringComparer.Ordinal)
            .ThenBy(row => row.Item.CorporateActionId)
            .ThenBy(row => row.Item.PricingDay)
            .ThenBy(row => row.Line.PricingErrorId)
            .ThenBy(row => row.Line.FundTaxQuarterId)
            .ThenBy(row => row.Item.FundExpenseName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Item.FundExpenseId)
            .ToList();
    }

    private static bool IsCharge(FundValuationLineKind kind) =>
        kind is FundValuationLineKind.ManagementFeePayable or FundValuationLineKind.ExpensePayable;
}
