using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports.CustomerStatement;

/// <summary>
/// Reads (b) to (e) of customer-statement R10 for one performance read: the accounts of the statement with the stored
/// valuations of their opening and closing days (R12), the Transactions of the period with their legs and details as the
/// transaction item gives them (R7), the originals of their Reversals, the names, the firm details and the custodian of
/// each quote currency. No figure is formed here.
/// </summary>
public sealed class CustomerStatementSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    public async Task<CustomerStatementSources> ReadAsync(
        Tenant tenant,
        User customer,
        CustomerPerformanceRead read,
        CustomerStatementBinding snapshot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(snapshot);

        var accounts = await db.Accounts.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && row.CustomerId == customer.Id)
            .OrderBy(row => row.Created)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var byPublicId = accounts.ToDictionary(row => row.PublicId);
        var statementAccounts = read.Accounts.Select(entry => byPublicId[entry.AccountId]).ToList();
        var closures = await ValuationDays.LastClosuresAsync(db, tenant.Id, statementAccounts.Select(row => row.Id).ToList(), cancellationToken);

        var days = statementAccounts.Select(account =>
        {
            var firstDay = ValuationDays.FirstDay(account.Created);
            var lastDay = ValuationDays.LastDay(account.Status, closures.GetValueOrDefault(account.Id));
            var closingDay = lastDay is { } last && last < snapshot.To ? last : snapshot.To;
            DateOnly? openingDay = firstDay < snapshot.From ? snapshot.From.AddDays(-1) : null;
            return (Account: account, FirstDay: firstDay, OpeningDay: openingDay, ClosingDay: closingDay, ClosedOn: lastDay);
        }).ToList();

        var valuations = await ValuationsAsync(tenant.Id, days.Select(day => (day.Account.Id, day.OpeningDay, day.ClosingDay)).ToList(), cancellationToken);
        var statement = days.Select(day => new StatementAccount(
                day.Account.PublicId,
                day.Account.Name,
                day.Account.Currency.Trim(),
                day.FirstDay,
                day.OpeningDay,
                day.OpeningDay is { } opening ? valuations.GetValueOrDefault((day.Account.Id, opening)) : null,
                day.ClosingDay,
                valuations.GetValueOrDefault((day.Account.Id, day.ClosingDay)),
                day.ClosedOn is { } closedOn && closedOn <= snapshot.To ? closedOn : null))
            .ToList();

        var statementIds = statementAccounts.Select(row => row.Id).ToList();
        var customerAccountIds = db.Accounts.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && row.CustomerId == customer.Id)
            .Select(row => row.Id);
        var start = new DateTimeOffset(snapshot.From.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = LedgerDay.End(snapshot.To);
        var transactions = await db.Transactions.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && row.BookedAt >= start && row.BookedAt < end
                          && (row.CashLegs.Any(leg => statementIds.Contains(leg.AccountId))
                              || row.SecurityLegs.Any(leg => statementIds.Contains(leg.AccountId))))
            .OrderBy(row => row.BookedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var originalIds = transactions.Where(row => row.OriginalTransactionId is not null).Select(row => row.OriginalTransactionId!.Value).Distinct().ToList();
        var originals = await db.Transactions.AsNoTracking().Where(row => originalIds.Contains(row.Id)).ToListAsync(cancellationToken);

        var items = await ItemsAsync(tenant, transactions.Concat(originals).DistinctBy(row => row.Id).ToList(), customerAccountIds, cancellationToken);
        var custodians = await db.SafekeepingAccounts.AsNoTracking()
            .Where(row => row.TenantId == tenant.Id && row.ManagedFundId == null && row.IsActive)
            .Select(row => new { row.Currency, row.CustodianName })
            .ToListAsync(cancellationToken);

        return new CustomerStatementSources(
            tenant.Name,
            tenant.FirmDetails,
            customer.Name,
            statement,
            accounts.Where(row => row.CustodyMode == CustodyMode.External).Select(row => row.Name).ToList(),
            transactions.Select(row => items[row.Id]).ToList(),
            originals.ToDictionary(row => row.PublicId, row => items[row.Id]),
            custodians.GroupBy(row => row.Currency.Trim(), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First().CustodianName, StringComparer.Ordinal),
            currencies.List().ToDictionary(currency => currency.Code, currency => currency.DecimalPlaces, StringComparer.Ordinal));
    }

    /// <summary>R10 (c): the stored valuations of the given days with their lines and the names of their Instruments.</summary>
    private async Task<Dictionary<(int AccountId, DateOnly Day), StatementValuation>> ValuationsAsync(
        int tenantId, IReadOnlyList<(int AccountId, DateOnly? OpeningDay, DateOnly ClosingDay)> wanted, CancellationToken cancellationToken)
    {
        var accountIds = wanted.Select(row => row.AccountId).ToList();
        var dates = wanted.SelectMany(row => row.OpeningDay is { } opening ? new[] { opening, row.ClosingDay } : [row.ClosingDay]).Distinct().ToList();
        var rows = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Lines)
            .Where(row => row.TenantId == tenantId && accountIds.Contains(row.AccountId) && dates.Contains(row.Date))
            .ToListAsync(cancellationToken);
        var instrumentIds = rows.SelectMany(row => row.Lines).Select(line => line.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => instrumentIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => new { row.PublicId, row.Symbol, row.Name }, cancellationToken);

        return rows
            .Where(row => wanted.Any(day => day.AccountId == row.AccountId && (day.ClosingDay == row.Date || day.OpeningDay == row.Date)))
            .ToDictionary(
                row => (row.AccountId, row.Date),
                row => new StatementValuation(row.Date, row.Cash, row.HoldingsValue, row.Total, row.Lines
                    .Select(line => new StatementHolding(
                        instruments[line.InstrumentId].PublicId,
                        instruments[line.InstrumentId].Symbol,
                        instruments[line.InstrumentId].Name,
                        line.Quantity,
                        line.LedgerQuantity,
                        line.Status,
                        line.PriceAmount,
                        line.PriceCurrency?.Trim(),
                        line.PriceDate,
                        line.MarketValue,
                        line.Value,
                        line.CostStatus,
                        line.Cost,
                        line.CostCurrency?.Trim(),
                        line.UnrealisedGain))
                    .OrderBy(line => line.Symbol, StringComparer.Ordinal)
                    .ThenBy(line => line.InstrumentId)
                    .ToList()));
    }

    /// <summary>R10 (d): each Transaction as the transaction item gives it, with the legs on the Customer's accounts.</summary>
    private async Task<Dictionary<int, TransactionDto>> ItemsAsync(
        Tenant tenant, IReadOnlyList<Transaction> transactions, IQueryable<int> visibleAccountIds, CancellationToken cancellationToken)
    {
        var legs = await TransactionLegReader.LoadAsync(db, transactions.Select(row => row.Id).ToList(), visibleAccountIds, cancellationToken);
        var linkedIds = transactions.SelectMany(row => new[] { row.OriginalTransactionId, row.ReversedByTransactionId })
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        var publicIds = await db.Transactions.AsNoTracking()
            .Where(row => linkedIds.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.PublicId, cancellationToken);

        return transactions.ToDictionary(row => row.Id, row => new TransactionDto
        {
            Id = row.PublicId,
            TenantId = tenant.PublicId,
            Type = row.Type.ToString(),
            Source = TransactionSourceMapping.ToDto(row.Source),
            Cash = legs.Cash[row.Id].ToList(),
            BookedAt = row.BookedAt,
            Memo = row.Memo,
            Reference = row.Reference,
            OriginalTransactionId = row.OriginalTransactionId is int original && publicIds.TryGetValue(original, out var originalId) ? originalId : null,
            ReversedByTransactionId = row.ReversedByTransactionId is int reversedBy && publicIds.TryGetValue(reversedBy, out var reversedById)
                ? reversedById
                : null,
            RowVersion = Convert.ToBase64String(row.RowVersion ?? []),
            Security = legs.Security[row.Id].ToList(),
            Fx = legs.Fx.GetValueOrDefault(row.Id),
            Adjustment = legs.Adjustment.GetValueOrDefault(row.Id),
            BankReceipt = legs.BankReceipt.GetValueOrDefault(row.Id),
            Payment = legs.Payment.GetValueOrDefault(row.Id),
            Interest = legs.Interest.GetValueOrDefault(row.Id),
            AdvisoryFee = legs.AdvisoryFee.GetValueOrDefault(row.Id),
            CorporateAction = legs.CorporateAction.GetValueOrDefault(row.Id),
            Execution = legs.Execution.GetValueOrDefault(row.Id),
            Migration = legs.Migration.GetValueOrDefault(row.Id),
            InKindTransfer = legs.InKindTransfer.GetValueOrDefault(row.Id),
            Dividend = legs.Dividend.GetValueOrDefault(row.Id),
            LedgerReplay = legs.LedgerReplay.GetValueOrDefault(row.Id),
            UnitDealing = legs.UnitDealing.GetValueOrDefault(row.Id),
            PricingErrorCompensation = legs.PricingErrorCompensation.GetValueOrDefault(row.Id),
            FundTax = legs.FundTax.GetValueOrDefault(row.Id)
        });
    }
}
