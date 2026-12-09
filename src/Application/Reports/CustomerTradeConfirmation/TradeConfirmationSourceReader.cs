using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerTradeConfirmation;

/// <summary>
/// Trade-confirmation R15: what a document reads. The fill and its order, the Transaction of the fill with its legs on
/// the Account and its details, the Reversal when there is one, the Instrument, the names and the firm details. No
/// price, no rate, no valuation and no balance. Every read names the Tenant of the execution.
/// </summary>
public sealed class TradeConfirmationSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The sources of the document of <paramref name="snapshot"/>, or null when its trade is not found in the
    /// Tenant, or its Account is not the Customer's (R16).</summary>
    public async Task<TradeConfirmationSources?> ReadAsync(
        int tenantId, TradeConfirmationSnapshot snapshot, CancellationToken cancellationToken)
    {
        var found = await (
                from fill in db.OrderFills.IgnoreQueryFilters().AsNoTracking()
                join order in db.Orders.IgnoreQueryFilters().AsNoTracking() on fill.OrderId equals order.Id
                join account in db.Accounts.IgnoreQueryFilters().AsNoTracking() on order.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                join tenant in db.Tenants.IgnoreQueryFilters().AsNoTracking() on fill.TenantId equals tenant.Id
                join instrument in db.Instruments.IgnoreQueryFilters().AsNoTracking() on order.InstrumentId equals instrument.Id
                where fill.TenantId == tenantId && order.TenantId == tenantId && account.TenantId == tenantId
                      && fill.PublicId == snapshot.FillId && order.PublicId == snapshot.OrderId
                      && customer.PublicId == snapshot.CustomerId
                select new { fill, order, account, customer.Name, tenant, instrument })
            .SingleOrDefaultAsync(cancellationToken);
        if (found?.fill.TransactionId is not { } transactionId)
        {
            return null;
        }

        var transaction = await LoadAsync(tenantId, transactionId, cancellationToken);
        if (transaction?.ExecutionDetail is not { } execution)
        {
            return null;
        }

        TradeReversalSource? reversal = null;
        if (found.fill.ReversalTransactionId is { } reversalId)
        {
            var reversed = await LoadAsync(tenantId, reversalId, cancellationToken);
            if (reversed is null)
            {
                return null;
            }

            reversal = new TradeReversalSource(
                reversed.PublicId, reversed.BookedAt,
                reversed.CashLegs.Where(leg => leg.AccountId == found.account.Id).Sum(leg => leg.Amount));
        }

        var accountId = found.account.Id;
        var principal = transaction.CashLegs.Where(leg => leg.AccountId == accountId && leg.Role == CashLegRole.Principal).ToList();
        var fees = transaction.CashLegs.Where(leg => leg.AccountId == accountId && leg.Role == CashLegRole.Fee).ToList();
        var fx = transaction.FxDetail is { } detail
            ? new TradeFxSource(detail.BaseCurrency, detail.QuoteCurrency, detail.Rate, detail.RateAsOfDate)
            : null;
        var trade = new TradeTransactionSource(
            transaction.PublicId,
            transaction.BookedAt,
            found.instrument.Symbol,
            found.instrument.Name,
            found.instrument.QuoteCurrency,
            transaction.SecurityLegs.Where(leg => leg.AccountId == accountId).Sum(leg => leg.Quantity),
            principal.Sum(leg => leg.Amount),
            fees.Count == 0 ? null : fees.Sum(leg => leg.Amount),
            execution.Price,
            execution.TradeDate,
            execution.SettlementDate,
            execution.BrokerReference,
            fx);
        var posted = found.fill;
        return new TradeConfirmationSources(
            found.tenant.Name,
            found.tenant.FirmDetails,
            found.Name,
            found.account.Name,
            found.account.Currency,
            new TradeOrderSource(found.order.Side, found.order.Quantity, found.order.PlacedAt, found.order.RebalanceId is not null),
            new TradeFillSource(posted.Status, posted.NetCash, posted.BrokenAt, posted.BreakReason, posted.BreakOutcome),
            trade,
            reversal,
            currencies.List().ToDictionary(currency => currency.Code, currency => currency.DecimalPlaces, StringComparer.Ordinal));
    }

    private Task<Transaction?> LoadAsync(int tenantId, int transactionId, CancellationToken cancellationToken) =>
        db.Transactions.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.CashLegs)
            .Include(row => row.SecurityLegs)
            .Include(row => row.FxDetail)
            .Include(row => row.ExecutionDetail)
            .SingleOrDefaultAsync(row => row.TenantId == tenantId && row.Id == transactionId, cancellationToken);
}
