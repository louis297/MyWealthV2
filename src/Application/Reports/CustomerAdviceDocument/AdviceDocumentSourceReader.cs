using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Disclosure;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Reports.CustomerAdviceDocument;

/// <summary>
/// Advice-document R15: what a document reads, through the readers the routes use, so that it says what they say. No price, no
/// valuation, no balance, no answer of an assessment, no decision and no disclosure line. The report job works inside the
/// Tenant of the execution, and every read names it.
/// </summary>
public sealed class AdviceDocumentSourceReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The record of <paramref name="snapshot"/>, or null when it is not one of that Customer in the Tenant
    /// (R16).</summary>
    public async Task<AdviceRecord?> FindAsync(int tenantId, AdviceDocumentSnapshot snapshot, CancellationToken cancellationToken)
    {
        var customer = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(user => user.TenantId == tenantId && user.PublicId == snapshot.CustomerId, cancellationToken);
        return customer is not null
               && await AdviceRecordReader.Of(db, customer).AnyAsync(row => row.PublicId == snapshot.AdviceRecordId, cancellationToken)
            ? await AdviceRecordReader.StoredAsync(db, customer, snapshot.AdviceRecordId, cancellationToken)
            : null;
    }

    /// <summary>What the document of a given record is made from.</summary>
    public async Task<AdviceDocumentSources> ReadAsync(AdviceRecord record, CancellationToken cancellationToken)
    {
        var (tenantId, givenOn) = (record.TenantId, record.GivenOn!.Value);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var customer = await db.Users.AsNoTracking()
            .SingleAsync(user => user.TenantId == tenantId && user.Id == record.CustomerId, cancellationToken);
        var item = await AdviceRecordReader.KeptItemAsync(db, record, cancellationToken);
        return new AdviceDocumentSources(
            tenant.Name,
            tenant.FirmDetails,
            customer.Name,
            item,
            await db.AdviceRecords.AnyAsync(
                row => row.TenantId == tenantId && row.Id == record.ReplacesAdviceRecordId && row.Status == AdviceRecordStatus.Given,
                cancellationToken),
            item.FactFind is { } factFind
                ? await FactFindReader.ReadVersionAsync(db, customer, factFind.Version, cancellationToken)
                : null,
            (await DisclosureReader.FeeRatesAsync(db, tenantId, givenOn, cancellationToken))
                .Select(rates => new AdviceDocumentFees(rates.Currency, rates.Bands)).ToList(),
            await TradeFeesAsync(tenantId, givenOn, cancellationToken),
            await StatementAsync(record, cancellationToken),
            await AdviserAsync(record, cancellationToken),
            currencies.List().ToDictionary(currency => currency.Code, currency => currency.DecimalPlaces, StringComparer.Ordinal));
    }

    /// <summary>R15 (d), R26: for each quote currency the schedule with the latest first day on or before
    /// <paramref name="day"/>, as it is now.</summary>
    private async Task<IReadOnlyList<AdviceDocumentTradeFees>> TradeFeesAsync(
        int tenantId, DateOnly day, CancellationToken cancellationToken) =>
        (await db.TradeFeeSchedules.AsNoTracking()
            .Include(schedule => schedule.BandRows)
            .Where(schedule => schedule.TenantId == tenantId && schedule.EffectiveFrom <= day)
            .ToListAsync(cancellationToken))
        .GroupBy(schedule => schedule.QuoteCurrency)
        .Select(schedules => schedules.MaxBy(schedule => schedule.EffectiveFrom)!)
        .OrderBy(schedule => schedule.QuoteCurrency, StringComparer.Ordinal)
        .Select(schedule => new AdviceDocumentTradeFees(
            schedule.QuoteCurrency,
            schedule.Bands.Select(band => new FeeBandDto(band.From, band.RatePercent)).ToList(),
            schedule.Minimum,
            schedule.Cap))
        .ToList();

    /// <summary>R15 (e), (f): whether what was written at <paramref name="writtenAt"/> is looked at as of the given day
    /// (advice-disclosure R29) and was there when the record was given.</summary>
    private static bool StoodAtTheGive(AdviceRecord record, DateTimeOffset writtenAt) =>
        DisclosureDays.Of(writtenAt) <= record.GivenOn && writtenAt <= record.GivenAt;

    /// <summary>R15 (e): the version of the disclosure statement that stood at the give.</summary>
    private async Task<AdviceDocumentStatement?> StatementAsync(AdviceRecord record, CancellationToken cancellationToken) =>
        (await DisclosureReader.StatementVersionsAsync(db, record.TenantId, cancellationToken))
        .LastOrDefault(version => StoodAtTheGive(record, version.WrittenAt)) is { } version
            ? new AdviceDocumentStatement(
                version.Number,
                version.SectionsInOrder().Select(section => new AdviceDocumentSection(section.Section, section.Text)).ToList())
            : null;

    /// <summary>R15 (f): what the firm had stated at the give about the person the record keeps as the Customer's Adviser, with
    /// the name the record keeps.</summary>
    private async Task<AdviceDocumentAdviser?> AdviserAsync(AdviceRecord record, CancellationToken cancellationToken)
    {
        var adviser = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(
                user => user.TenantId == record.TenantId && user.Id == record.AdviserUserId && user.Role == UserRole.Adviser,
                cancellationToken);
        return adviser is not null
               && (await DisclosureReader.AdviserVersionsAsync(db, adviser, cancellationToken))
               .LastOrDefault(version => StoodAtTheGive(record, version.WrittenAt)) is { } version
            ? new AdviceDocumentAdviser(record.AdviserName!, version.FinancialAdviser, version.Reliability)
            : null;
    }
}
