using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.LedgerChecks;

/// <summary>
/// Writes a hand entry of an External account straight in the database, as the create routes did before the entry
/// check (docs/features/backdated-entries.md §10, "Tests that change first"): the cash and the quantity of now decide,
/// a <c>Sell</c>, <c>StockOut</c> or <c>Split</c> takes its figures from the <c>Holdings</c> row, and the row is set to
/// the sum of the legs. No ledger replay runs. It builds a past that the routes now refuse or repair.
/// </summary>
internal static class PostedBeforeTheEntryCheck
{
    /// <summary>A <c>TransferIn</c> or <c>TransferOut</c> (signed amount).</summary>
    public static async Task<Guid> InsertCashAsync(Guid accountId, string type, decimal amount, string bookedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var cash = await CashAsync(db, account.Id);
        var count = await db.TransactionCashLegs.IgnoreQueryFilters().CountAsync(leg => leg.AccountId == account.Id);
        var transaction = Transaction.Post(
            account.TenantId, account.Id, Enum.Parse<TransactionType>(type), amount, account.Currency,
            DateTimeOffset.Parse(bookedAt), memo: null, reference: null, TransactionSource.Manual, cash, count);
        await SaveAsync(db, transaction);
        return transaction.PublicId;
    }

    /// <summary>A <c>Buy</c> or <c>Sell</c> (with <paramref name="price"/> and, across currencies,
    /// <paramref name="fxRate"/>), a <c>StockIn</c> (with <paramref name="cost"/>), a <c>StockOut</c>, or a
    /// <c>Split</c>, <c>Bonus</c> or <c>Scrip</c> (the new total as <paramref name="quantity"/>).</summary>
    public static async Task<Guid> InsertSecurityAsync(
        Guid accountId,
        string type,
        Guid instrumentId,
        decimal quantity,
        string bookedAt,
        decimal? price = null,
        decimal? cost = null,
        decimal? fxRate = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var instrument = await db.Instruments.IgnoreQueryFilters().SingleAsync(row => row.PublicId == instrumentId);
        var holding = await db.Holdings.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.AccountId == account.Id && row.InstrumentId == instrument.Id);
        var cash = await CashAsync(db, account.Id);
        var at = DateTimeOffset.Parse(bookedAt);
        var quote = instrument.QuoteCurrency.Trim();
        var accountCurrency = account.Currency.Trim();
        var rate = string.Equals(quote, accountCurrency, StringComparison.Ordinal)
            ? null
            : AppliedFxRate.Create(quote, accountCurrency, fxRate!.Value, DateOnly.FromDateTime(at.UtcDateTime), AppliedFxRate.CallerSource);
        var held = holding?.Quantity ?? 0m;
        var heldCost = holding?.CostAmount ?? 0m;
        var transactionType = Enum.Parse<TransactionType>(type);
        var transaction = transactionType switch
        {
            TransactionType.Buy => Transaction.PostBuy(
                account.TenantId, account.Id, account.Type, accountCurrency, instrument.Id, quantity, Money.Create(price!.Value, quote),
                fxRate ?? 1m, at, memo: null, reference: null, TransactionSource.Manual, cash, appliedRate: rate),
            TransactionType.Sell => Transaction.PostSell(
                account.TenantId, account.Id, account.Type, accountCurrency, instrument.Id, quantity, Money.Create(price!.Value, quote),
                fxRate ?? 1m, at, memo: null, reference: null, TransactionSource.Manual, cash, held, heldCost, appliedRate: rate),
            TransactionType.StockIn => Transaction.PostStockIn(
                account.TenantId, account.Id, account.Type, instrument.Id, quantity, cost!.Value, quote, at, memo: null, reference: null,
                TransactionSource.Manual),
            TransactionType.StockOut => Transaction.PostStockOut(
                account.TenantId, account.Id, account.Type, instrument.Id, quantity, quote, at, memo: null, reference: null,
                TransactionSource.Manual, held, heldCost),
            _ => Transaction.PostSplit(
                account.TenantId, account.Id, account.Type, transactionType, instrument.Id, quantity, quote, at, memo: null,
                reference: null, TransactionSource.Manual, held, heldCost)
        };
        await SaveAsync(db, transaction);
        await SyncHoldingAsync(db, account.TenantId, account.Id, instrument.Id, quote);
        return transaction.PublicId;
    }

    /// <summary>Units of a managed fund issued to an Account whose deposit of the same day pays for them, at a price of 1
    /// (docs/features/fund-dealing.md R21). Returns the id of the Transaction.</summary>
    public static async Task<int> InsertUnitIssueAsync(Guid accountId, Instrument unit, DateOnly pricingDay, decimal units, string bookedAt)
    {
        await InsertCashAsync(accountId, "TransferIn", units, bookedAt);
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var transaction = Transaction.PostUnitIssue(
            account.TenantId, account.Id, account.Currency.Trim(), unit.Id, new UnitDealing(unit.ManagedFundId!.Value, pricingDay, 1m, units),
            units, DateTimeOffset.Parse(bookedAt), TransactionSource.DealingInstruction(Guid.NewGuid()), await CashAsync(db, account.Id));
        await SaveAsync(db, transaction);
        await SyncHoldingAsync(db, account.TenantId, account.Id, unit.Id, account.Currency.Trim());
        return transaction.Id;
    }

    private static async Task<decimal> CashAsync(ApplicationDbContext db, int accountId) =>
        await db.TransactionCashLegs.IgnoreQueryFilters().Where(leg => leg.AccountId == accountId)
            .Select(leg => (decimal?)leg.Amount).SumAsync() ?? 0m;

    private static async Task SaveAsync(ApplicationDbContext db, Transaction transaction)
    {
        transaction.CreatedBy = "test";
        transaction.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        transaction.SecurityLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync();
    }

    /// <summary>The row is the sum of the legs, as <c>HoldingProjection</c> wrote it.</summary>
    private static async Task SyncHoldingAsync(ApplicationDbContext db, int tenantId, int accountId, int instrumentId, string currency)
    {
        var legs = await db.TransactionSecurityLegs.IgnoreQueryFilters()
            .Where(row => row.AccountId == accountId && row.InstrumentId == instrumentId)
            .Select(row => new { row.Quantity, row.CostAmount })
            .ToListAsync();
        var quantity = legs.Sum(row => row.Quantity);
        var cost = legs.Sum(row => row.CostAmount);
        var holding = await db.Holdings.IgnoreQueryFilters()
            .SingleOrDefaultAsync(row => row.AccountId == accountId && row.InstrumentId == instrumentId);
        if (holding is null)
        {
            if (quantity != 0m)
            {
                var created = Holding.Create(tenantId, accountId, instrumentId, quantity, cost, currency);
                created.CreatedBy = "test";
                db.Holdings.Add(created);
            }
        }
        else if (quantity == 0m || holding.ReplaceTotals(quantity, cost, holding.CostCurrency))
        {
            db.Holdings.Remove(holding);
        }

        await db.SaveChangesAsync();
    }
}
