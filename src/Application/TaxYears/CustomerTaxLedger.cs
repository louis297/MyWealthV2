using System.Data;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.PeriodClose;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Tax;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.TaxYears;

/// <summary>The one place a tax year is worked out (tax-year-events §7).</summary>
public interface ICustomerTaxLedger
{
    Task<CustomerTaxLedgerRead> ReadAsync(int tenantId, int customerId, int taxYear, CancellationToken cancellationToken);
}

/// <summary>A tax year with the Accounts and the Instruments its ids name.</summary>
public sealed record CustomerTaxLedgerRead(
    CustomerTaxYear Year,
    IReadOnlyDictionary<int, Guid> AccountIds,
    IReadOnlyDictionary<int, ValuedInstrument> Instruments)
{
    /// <summary>Fund-tax-statements R42: the tax summaries of the Customer in the managed funds of the firm, by the name of the fund, then
    /// that of the Account. In no figure of <see cref="Year"/>.</summary>
    public IReadOnlyList<UnitHolderTaxSummaryRow> ManagedFundTax { get; init; } = [];
}

/// <summary>
/// Tax-year-events §7: the Customer's Accounts, the facts of R6, <see cref="TaxLedger.Build"/>, the <c>Interest</c> of the
/// tax year (income-summary §7), the rate rows the events and the interest of the year and the tax cost walk need
/// (tax-cost-threshold §7), the treatments of earlier tax years, the values of the opening, the closing and each arrival or departure through
/// <see cref="IValueAccount.ForPositionAsync"/>, the treatments, then <see cref="CustomerTaxYear.Compute"/>. Reads ignore
/// the tenant filter and name the Tenant themselves, so that a <c>worker</c> run can call this later.
/// Closed-tax-year R5: all of it, with the close date of the Tenant, in one SNAPSHOT database transaction.
/// </summary>
public class CustomerTaxLedger(
    IApplicationDbContext db,
    IAccountPositions positions,
    IValueAccount valueAccount,
    IFxRate fxRates,
    ICurrencyCatalog currencies) : ICustomerTaxLedger
{
    public async Task<CustomerTaxLedgerRead> ReadAsync(int tenantId, int customerId, int taxYear, CancellationToken cancellationToken)
    {
        // Closed-tax-year R5: the close date and the whole ledger of the read in one SNAPSHOT database transaction, so the
        // answer is the ledger of one instant and the mark belongs to it. SNAPSHOT takes no lock (tax-year-events R2).
        CustomerTaxLedgerRead? read = null;
        await db.ExecuteInTransactionAsync(
            IsolationLevel.Snapshot,
            async token => read = await ReadInSnapshotAsync(tenantId, customerId, taxYear, token),
            cancellationToken);
        return read!;
    }

    private async Task<CustomerTaxLedgerRead> ReadInSnapshotAsync(int tenantId, int customerId, int taxYear, CancellationToken cancellationToken)
    {
        // Closed-tax-year R4: the close date of the Tenant, read with no lock hint.
        var closedThrough = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.Id == tenantId)
            .Select(tenant => tenant.ClosedThrough)
            .SingleAsync(cancellationToken);

        // Closed-day-market-data R8, R12: the close date changes of the Tenant in the same snapshot; a rate of a closed
        // day is read without its late rows.
        var cut = await ClosedDayCut.ReadAsync(db, tenantId, cancellationToken);

        var from = TaxYear.Start(taxYear);
        var to = TaxYear.End(taxYear);

        // R5: every Account of the Customer, of both custody modes and any status.
        var accounts = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(account => account.TenantId == tenantId && account.CustomerId == customerId)
            .ToListAsync(cancellationToken);
        var byId = accounts.ToDictionary(account => account.Id);

        var facts = await FactsAsync(tenantId, byId, to, cancellationToken);
        var events = TaxLedger.Build(facts);

        var instrumentIds = events.Select(e => e.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking()
            .Include(instrument => instrument.FifTreatments)
            .Where(instrument => instrument.TenantId == tenantId && instrumentIds.Contains(instrument.Id))
            .ToListAsync(cancellationToken);
        var treatments = instruments.ToDictionary(instrument => instrument.Id, instrument => Treatment(instrument, taxYear));

        var ofYear = events.Where(e => e.BookedAt >= from && e.BookedAt < to).ToList();

        // Tax-cost-threshold R4, R14, R22: the Instruments whose tax cost is walked, the rate rows of that walk from the
        // Customer's first event on, and their treatment for every earlier tax year they have an event in or after.
        var costed = events.Select(e => e.InstrumentId)
            .Distinct()
            .Where(id => CustomerTaxYear.NeedsValue(treatments.GetValueOrDefault(id)?.FifTreatment ?? FifTreatment.NotClassified))
            .ToHashSet();
        // Income-summary R3, R5: the Interest of the tax year, and the rate rows its UTC dates need.
        var interest = TaxLedger.BuildInterest(await InterestFactsAsync(tenantId, byId, from, to, cancellationToken));
        var rates = await RatesAsync(
            YearKeys(ofYear).Union(TaxCostLedger.RateKeys(events, costed)).Union(InterestKeys(interest)), cut, cancellationToken);
        var earlierTreatments = EarlierTreatments(events, instruments.Where(instrument => costed.Contains(instrument.Id)), taxYear);

        var basisChanges = new Dictionary<int, IReadOnlyList<BasisChange>>();
        var valued = treatments.Where(row => CustomerTaxYear.NeedsValue(row.Value.FifTreatment)).Select(row => row.Key).ToHashSet();
        var values = new TaxYearValues(
            await LinesAtAsync(events, from, TaxYear.OpeningDay(taxYear), valued, byId, basisChanges, cancellationToken),
            await LinesAtAsync(events, to, TaxYear.ClosingDay(taxYear), valued, byId, basisChanges, cancellationToken),
            await MarketValuesAsync(ofYear, byId, cancellationToken));

        var year = CustomerTaxYear.Compute(
            taxYear, events, treatments, rates, values, Places(CustomerTaxYear.Nzd), earlierTreatments, interest, closedThrough);
        // Fund-tax-statements R42: read in the same snapshot, and in no figure of the year.
        var managedFundTax = await UnitHolderTaxSummaries.OfAccountsAsync(db, tenantId, [.. byId.Keys], taxYear, cancellationToken);
        return new CustomerTaxLedgerRead(
            year,
            accounts.ToDictionary(account => account.Id, account => account.PublicId),
            instruments.ToDictionary(
                instrument => instrument.Id,
                instrument => new ValuedInstrument(
                    instrument.Id, instrument.PublicId, instrument.Symbol, instrument.Name, Code(instrument.QuoteCurrency))))
        {
            ManagedFundTax = managedFundTax
        };
    }

    /// <summary>
    /// R6, R7: every Transaction with a security leg on one of the Accounts, and every <c>Dividend</c> with a cash leg on
    /// one of them, booked before <paramref name="end"/>; a reversed one and a Reversal are not read.
    /// </summary>
    private async Task<List<LedgerFact>> FactsAsync(
        int tenantId, IReadOnlyDictionary<int, Account> accounts, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var accountIds = accounts.Keys.ToList();
        var transactions = db.Transactions.IgnoreQueryFilters()
            .Where(transaction => transaction.TenantId == tenantId
                                  && transaction.BookedAt < end
                                  && transaction.ReversedByTransactionId == null
                                  && transaction.Type != TransactionType.Reversal);

        var securityLegs = await (
                from leg in db.TransactionSecurityLegs.IgnoreQueryFilters()
                join transaction in transactions on leg.TransactionId equals transaction.Id
                where leg.TenantId == tenantId && accountIds.Contains(leg.AccountId)
                select new { leg.Id, leg.TransactionId, leg.AccountId, leg.InstrumentId, leg.Quantity, leg.CostAmount, leg.CostCurrency })
            .ToListAsync(cancellationToken);

        var tradeTypes = new[]
        {
            TransactionType.Buy, TransactionType.Sell, TransactionType.Dividend, TransactionType.UnitIssue, TransactionType.UnitCancellation
        };
        var cashLegs = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join transaction in transactions on leg.TransactionId equals transaction.Id
                join tax in db.TransactionTaxDetails.IgnoreQueryFilters() on leg.Id equals tax.CashLegId into taxes
                from tax in taxes.DefaultIfEmpty()
                where leg.TenantId == tenantId && accountIds.Contains(leg.AccountId) && tradeTypes.Contains(transaction.Type)
                select new { leg.TransactionId, leg.AccountId, leg.Role, leg.Amount, leg.Currency, Kind = (TaxKind?)tax.Kind })
            .ToListAsync(cancellationToken);

        var ids = securityLegs.Select(leg => leg.TransactionId)
            .Concat(cashLegs.Select(leg => leg.TransactionId))
            .Distinct()
            .ToList();
        var headers = await transactions
            .Where(transaction => ids.Contains(transaction.Id))
            .Select(transaction => new
            {
                transaction.Id,
                transaction.PublicId,
                transaction.BookedAt,
                transaction.Type,
                transaction.ReversedByTransactionId,
                InKind = transaction.InKindTransferDetail == null
                    ? null
                    : new { transaction.InKindTransferDetail.ChangesBeneficialOwner, transaction.InKindTransferDetail.AcquiredOn }
            })
            .ToListAsync(cancellationToken);
        var dividends = await db.TransactionDividendDetails.IgnoreQueryFilters()
            .Where(detail => detail.TenantId == tenantId && ids.Contains(detail.TransactionId))
            .Select(detail => new { detail.TransactionId, detail.InstrumentId, detail.Quantity, detail.TaxSource, detail.ImputationCredit })
            .ToDictionaryAsync(detail => detail.TransactionId, cancellationToken);

        var securityByTransaction = securityLegs.ToLookup(leg => leg.TransactionId);
        var cashByTransaction = cashLegs.ToLookup(leg => leg.TransactionId);
        return headers
            .Where(header => header.Type != TransactionType.Dividend || dividends.ContainsKey(header.Id))
            .Select(header => new LedgerFact(
                header.Id,
                header.PublicId,
                header.BookedAt,
                header.Type,
                header.ReversedByTransactionId is not null,
                cashByTransaction[header.Id]
                    .Select(leg => new LedgerCashLeg(leg.AccountId, accounts[leg.AccountId].CustodyMode, leg.Role, leg.Amount, Code(leg.Currency), leg.Kind))
                    .ToList(),
                securityByTransaction[header.Id]
                    .Select(leg => new LedgerSecurityLeg(
                        leg.Id, leg.AccountId, accounts[leg.AccountId].CustodyMode, leg.InstrumentId, leg.Quantity, leg.CostAmount, Code(leg.CostCurrency)))
                    .ToList(),
                dividends.TryGetValue(header.Id, out var dividend)
                    ? new LedgerDividend(dividend.InstrumentId, dividend.Quantity, dividend.TaxSource, dividend.ImputationCredit)
                    : null,
                header.InKind is null ? null : new LedgerInKindTransfer(header.InKind.ChangesBeneficialOwner, header.InKind.AcquiredOn)))
            .ToList();
    }

    /// <summary>
    /// Income-summary R3: every <c>Interest</c> with a cash leg on one of the Accounts, booked in
    /// <c>[from, end)</c>, with its legs on them, their tax kinds and its interest detail; a reversed one is not read.
    /// </summary>
    private async Task<List<LedgerFact>> InterestFactsAsync(
        int tenantId, IReadOnlyDictionary<int, Account> accounts, DateTimeOffset from, DateTimeOffset end, CancellationToken cancellationToken)
    {
        var accountIds = accounts.Keys.ToList();
        var transactions = db.Transactions.IgnoreQueryFilters()
            .Where(transaction => transaction.TenantId == tenantId
                                  && transaction.Type == TransactionType.Interest
                                  && transaction.BookedAt >= from
                                  && transaction.BookedAt < end
                                  && transaction.ReversedByTransactionId == null);
        var legs = await (
                from leg in db.TransactionCashLegs.IgnoreQueryFilters()
                join transaction in transactions on leg.TransactionId equals transaction.Id
                join tax in db.TransactionTaxDetails.IgnoreQueryFilters() on leg.Id equals tax.CashLegId into taxes
                from tax in taxes.DefaultIfEmpty()
                where leg.TenantId == tenantId && accountIds.Contains(leg.AccountId)
                select new
                {
                    leg.TransactionId, transaction.PublicId, transaction.BookedAt, leg.AccountId, leg.Role, leg.Amount, leg.Currency,
                    Kind = (TaxKind?)tax.Kind
                })
            .ToListAsync(cancellationToken);

        var ids = legs.Select(leg => leg.TransactionId).Distinct().ToList();
        var details = await db.TransactionInterestDetails.IgnoreQueryFilters()
            .Where(detail => detail.TenantId == tenantId && ids.Contains(detail.TransactionId))
            .Select(detail => new { detail.TransactionId, detail.PeriodFrom, detail.PeriodTo, detail.Days })
            .ToDictionaryAsync(detail => detail.TransactionId, cancellationToken);

        return legs
            .GroupBy(leg => leg.TransactionId)
            .Select(transaction => new LedgerFact(
                transaction.Key,
                transaction.First().PublicId,
                transaction.First().BookedAt,
                TransactionType.Interest,
                false,
                transaction
                    .Select(leg => new LedgerCashLeg(leg.AccountId, accounts[leg.AccountId].CustodyMode, leg.Role, leg.Amount, Code(leg.Currency), leg.Kind))
                    .ToList(),
                [],
                Interest: details.TryGetValue(transaction.Key, out var detail)
                    ? new LedgerInterest(detail.PeriodFrom, detail.PeriodTo, detail.Days)
                    : null))
            .ToList();
    }

    /// <summary>Income-summary R5: each currency other than NZD and each UTC date of a <c>bookedAt</c> of the interest.</summary>
    private static IEnumerable<(string Currency, DateOnly Date)> InterestKeys(IEnumerable<TaxInterest> interest) =>
        interest
            .Where(item => item.Currency is { Length: > 0 } && item.Currency != CustomerTaxYear.Nzd)
            .Select(item => (item.Currency, LedgerDay.Of(item.BookedAt)));

    /// <summary>R26: the treatment for the year and what a report keeps of it.</summary>
    private static TaxTreatment Treatment(Instrument instrument, int taxYear) =>
        instrument.FifTreatmentRowFor(taxYear) is { } row
            ? new TaxTreatment(row.Treatment, row.TaxYear, row.Note, instrument.IssuerCountry)
            : TaxTreatment.NotClassified(instrument.IssuerCountry);

    /// <summary>R18: each currency other than NZD and each UTC date of a <c>bookedAt</c> of the events of the year.</summary>
    private static IEnumerable<(string Currency, DateOnly Date)> YearKeys(IEnumerable<TaxEvent> events) =>
        events
            .Select(e => (Currency: e.Trade?.Currency ?? e.Dividend?.Currency, Date: LedgerDay.Of(e.BookedAt)))
            .Where(key => key.Currency is { Length: > 0 } && key.Currency != CustomerTaxYear.Nzd)
            .Select(key => (key.Currency!, key.Date));

    /// <summary>
    /// Tax-cost-threshold R22: the treatment of each Instrument for every tax year from the year of its first event to
    /// the year before <paramref name="taxYear"/> (instrument-tax-attributes R11).
    /// </summary>
    private static Dictionary<(int InstrumentId, int TaxYear), FifTreatment> EarlierTreatments(
        IReadOnlyList<TaxEvent> events, IEnumerable<Instrument> instruments, int taxYear)
    {
        var treatments = new Dictionary<(int InstrumentId, int TaxYear), FifTreatment>();
        foreach (var instrument in instruments)
        {
            var first = TaxYear.Of(events.First(e => e.InstrumentId == instrument.Id).BookedAt);
            for (var year = first; year < taxYear; year++)
            {
                treatments[(instrument.Id, year)] = instrument.FifTreatmentFor(year);
            }
        }

        return treatments;
    }

    /// <summary>
    /// R18, R21 and tax-cost-threshold R14: for each key, the stored row of the pair into NZD with the latest date on or
    /// before it; for a closed day of the Tenant, among the rows stored before it was closed (closed-day-market-data
    /// R5, R12). A missing pair is passed on as none, never as a number (fx-rates R7).
    /// </summary>
    private async Task<Dictionary<(string Currency, DateOnly Date), StoredRate>> RatesAsync(
        IEnumerable<(string Currency, DateOnly Date)> keys, ClosedDayCut cut, CancellationToken cancellationToken)
    {
        var rates = new Dictionary<(string Currency, DateOnly Date), StoredRate>();
        foreach (var (currency, date) in keys.Distinct())
        {
            try
            {
                var asOf = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var reading = await fxRates.GetRateDetailAsync(
                    currency, CustomerTaxYear.Nzd, asOf, cancellationToken, cut.StoredBefore(date));
                rates[(currency, date)] = new StoredRate(reading.Rate, reading.AsOfDate, reading.Source.Trim());
            }
            catch (FxRateNotFoundException)
            {
                // R21: the event is NoRate.
            }
        }

        return rates;
    }

    /// <summary>
    /// R22: each Account's quantity at <paramref name="at"/> of the Instruments that need a value (R23), valued as of
    /// <paramref name="day"/> in NZD with the Account's basis changes and the position cut at the instant.
    /// </summary>
    private async Task<List<TaxValueLine>> LinesAtAsync(
        IReadOnlyList<TaxEvent> events,
        DateTimeOffset at,
        DateOnly day,
        IReadOnlySet<int> valued,
        IReadOnlyDictionary<int, Account> accounts,
        Dictionary<int, IReadOnlyList<BasisChange>> basisChanges,
        CancellationToken cancellationToken)
    {
        var lines = new List<TaxValueLine>();
        foreach (var group in TaxLedger.QuantitiesAt(events, at)
                     .Where(quantity => valued.Contains(quantity.InstrumentId))
                     .GroupBy(quantity => quantity.AccountId))
        {
            var account = accounts[group.Key];
            if (!basisChanges.TryGetValue(account.Id, out var changes))
            {
                changes = await positions.BasisChangesAsync(account, cancellationToken);
                basisChanges[account.Id] = changes;
            }

            var position = new AccountPosition(day, 0m, group.Select(q => new PositionLine(q.InstrumentId, q.Quantity)).ToList(), at);
            var read = await valueAccount.ForPositionAsync(account, position, CustomerTaxYear.Nzd, changes, cancellationToken);
            lines.AddRange(read.Valuation.Lines.Select(line => new TaxValueLine(account.Id, account.CustodyMode, line)));
        }

        return lines;
    }

    /// <summary>R14: an arrival or a departure of the year, as a position of that one line on the UTC date of its
    /// <c>bookedAt</c>, in NZD, with no basis change.</summary>
    private async Task<Dictionary<int, ValuationLine>> MarketValuesAsync(
        IEnumerable<TaxEvent> events, IReadOnlyDictionary<int, Account> accounts, CancellationToken cancellationToken)
    {
        var lines = new Dictionary<int, ValuationLine>();
        foreach (var taxEvent in events.Where(e => e.Kind is TaxEventKind.Arrival or TaxEventKind.Departure))
        {
            var day = LedgerDay.Of(taxEvent.BookedAt);
            var position = new AccountPosition(day, 0m, [new PositionLine(taxEvent.InstrumentId, Math.Abs(taxEvent.Quantity))]);
            var read = await valueAccount.ForPositionAsync(
                accounts[taxEvent.AccountId], position, CustomerTaxYear.Nzd, [], cancellationToken);
            lines[taxEvent.Ordinal] = read.Valuation.Lines.Single();
        }

        return lines;
    }

    private int Places(string currency) =>
        currencies.TryGet(currency)?.DecimalPlaces
        ?? throw new InvalidOperationException($"Currency {currency} is not in the catalog.");

    private static string Code(string currency) => currency.Trim().ToUpperInvariant();
}
