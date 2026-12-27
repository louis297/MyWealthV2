using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Income;

/// <summary>Fund-income R30: a stored fund income with what each line shows of the row it names.</summary>
internal static class FundIncomeReader
{
    public static async Task<FundIncomeDto> ItemAsync(IApplicationDbContext db, ManagedFund fund, FundIncome stored, CancellationToken cancellationToken)
    {
        var lines = await LinesAsync(db, fund, stored, cancellationToken);
        var runId = await db.ValuationRuns.IgnoreQueryFilters().Where(run => run.TenantId == fund.TenantId && run.Id == stored.ValuationRunId)
            .Select(run => run.PublicId).SingleAsync(cancellationToken);
        return new FundIncomeDto(
            fund.PublicId, stored.Date, stored.TaxYear, stored.DaysInTaxYear, FundTaxSettings.Currency, stored.AssessableIncome, stored.Deductions,
            stored.NetAmount, stored.TaxableAmount, stored.NotIncomeAmount, stored.ImputationCredits, stored.ForeignTaxCredits, stored.Complete,
            stored.IncompleteLines, lines, runId, stored.WorkedOutAt);
    }

    /// <summary>R30: the holdings by symbol, the dividends by symbol and corporate action, the interest and the sales by the time they were
    /// booked, the management fee, and the expenses by name.</summary>
    private static async Task<List<FundIncomeLineDto>> LinesAsync(
        IApplicationDbContext db, ManagedFund fund, FundIncome income, CancellationToken cancellationToken)
    {
        var accountIds = income.Lines.Where(line => line.AccountId != null).Select(line => line.AccountId!.Value).Distinct().ToList();
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && accountIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Name })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var instrumentIds = income.Lines.Where(line => line.InstrumentId != null).Select(line => line.InstrumentId!.Value).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && instrumentIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.Symbol, row.Name })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var entitlementIds = income.Lines.Where(line => line.CorporateActionEntitlementId != null)
            .Select(line => line.CorporateActionEntitlementId!.Value).ToList();
        var dividends = await (
                from entitlement in db.CorporateActionEntitlements.IgnoreQueryFilters().AsNoTracking()
                join action in db.CorporateActions.IgnoreQueryFilters() on entitlement.CorporateActionId equals action.Id
                where entitlement.TenantId == fund.TenantId && entitlementIds.Contains(entitlement.Id)
                select new { entitlement.Id, entitlement.GrossAmount, ActionId = action.PublicId })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var transactionIds = income.Lines.Where(line => line.TransactionId != null).Select(line => line.TransactionId!.Value).ToList();
        var transactions = await db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && transactionIds.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, row.BookedAt })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var accrualIds = income.Lines.Where(line => line.Kind == FundIncomeLineKind.Expense).Select(line => line.FundChargeAccrualId!.Value).ToList();
        var expenses = await (
                from accrual in db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
                join expense in db.FundExpenses.IgnoreQueryFilters() on accrual.FundExpenseId equals expense.Id
                where accrual.TenantId == fund.TenantId && accrualIds.Contains(accrual.Id)
                select new { accrual.Id, expense.PublicId, expense.Name })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        return income.Lines
            .Select(line =>
            {
                var account = line.AccountId is { } accountId ? accounts[accountId] : null;
                var instrument = line.InstrumentId is { } instrumentId ? instruments[instrumentId] : null;
                var dividend = line.CorporateActionEntitlementId is { } entitlementId ? dividends[entitlementId] : null;
                var transaction = line.TransactionId is { } transactionId ? transactions[transactionId] : null;
                var expense = line.Kind == FundIncomeLineKind.Expense ? expenses[line.FundChargeAccrualId!.Value] : null;
                return (Line: line, Item: new FundIncomeLineDto
                {
                    Kind = line.Kind.ToString(),
                    Status = line.Status.ToString(),
                    Reason = line.Reason?.ToString(),
                    AccountId = account?.PublicId,
                    AccountName = account?.Name,
                    InstrumentId = instrument?.PublicId,
                    Symbol = instrument?.Symbol,
                    Name = instrument?.Name,
                    Treatment = line.Treatment?.ToString(),
                    Quantity = line.Quantity,
                    ValuationDate = line.Kind == FundIncomeLineKind.Holding ? income.Date.AddDays(-1) : null,
                    CorporateActionId = dividend?.ActionId,
                    ExDay = line.ExDay,
                    TransactionId = transaction?.PublicId,
                    BookedAt = transaction?.BookedAt,
                    FundExpenseId = expense?.PublicId,
                    FundExpenseName = expense?.Name,
                    Currency = line.Currency,
                    SourceAmount = line.SourceAmount,
                    Fx = line.FxRate is { } rate ? new AccountValuationFxDto(rate, line.FxDate!.Value, line.FxSource!) : null,
                    GrossAmount = dividend?.GrossAmount,
                    ImputationCredit = line.ImputationCredit,
                    ForeignTax = line.ForeignTax,
                    OpeningValue = line.OpeningValue,
                    FairDividendRate = line.FairDividendRate,
                    Amount = line.Amount
                });
            })
            .OrderBy(row => row.Line.Kind == FundIncomeLineKind.Disposal ? FundIncomeLineKind.Interest : row.Line.Kind)
            .ThenBy(row => row.Item.BookedAt)
            .ThenBy(row => row.Item.Symbol, StringComparer.Ordinal)
            .ThenBy(row => row.Item.CorporateActionId)
            .ThenBy(row => row.Item.FundExpenseName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Line.Id)
            .Select(row => row.Item)
            .ToList();
    }
}
