using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R16: what decides which quarter ends a fund has and whether one is ready.</summary>
internal sealed record FundUpdateState(ManagedFund Fund, DateOnly? FirstPriceDay, DateOnly? MultiRatePieFrom)
{
    public static async Task<FundUpdateState> ReadAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken) => new(
        fund,
        await FundReturnReader.FirstPriceDayAsync(db, fund, cancellationToken),
        await FundTaxSettingsReader.Of(db, fund).Select(row => (DateOnly?)row.MultiRatePieFrom).SingleOrDefaultAsync(cancellationToken));

    /// <summary>The latest first; none for a fund with no unit.</summary>
    public IReadOnlyList<DateOnly> QuarterEnds(DateOnly today) =>
        Fund.HasUnit ? FundUpdateQuarter.QuarterEndsOf(FirstPriceDay ?? Fund.StartDate, today) : [];

    public FundUpdateNotReady? NotReady(DateOnly quarterEnd) =>
        FundUpdateQuarter.Readiness(FirstPriceDay, Fund.DealtThrough, MultiRatePieFrom, Fund.AttributedThrough, quarterEnd);
}

/// <summary>Fund-update R17: everything the figures of a ready quarter end rest on, for the read and for the report. The caller runs it in
/// one database transaction at SNAPSHOT. Every query names the Tenant of the fund: a SystemAdmin and the <c>worker</c> read it too.</summary>
internal static class FundUpdateFiguresReader
{
    public static async Task<FundUpdateFigures> ReadAsync(
        IApplicationDbContext db, ICurrencyCatalog currencies, ManagedFund fund, DateOnly quarterEnd, FundUpdateSettings? settings,
        CancellationToken cancellationToken)
    {
        var valuation = await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .SingleAsync(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == quarterEnd, cancellationToken);
        var (from, to, _) = FundChargesOfYear.PeriodOf(fund.StartDate, quarterEnd);
        var values = await db.FundValuations.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= from && row.Date <= to)
            .Select(row => new FundValueOfDay(row.Date, row.NetAssetValue, row.Complete))
            .ToListAsync(cancellationToken);
        var charges = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= from && row.Date <= to)
            .Select(row => new FundChargeOfDay(row.Date, row.Kind, row.Amount, row.Complete))
            .ToListAsync(cancellationToken);
        return FundUpdateFigures.Of(new FundUpdateInputs(
            quarterEnd, fund.StartDate, await FundReturnReader.ReadAsync(db, fund, quarterEnd, cancellationToken),
            valuation.NetAssetValue, valuation.Complete,
            await AssetsAsync(db, valuation, currencies.TryGet(fund.BaseCurrency.Trim())?.DecimalPlaces ?? 2, cancellationToken),
            values, charges,
            await FundTargetInvestmentMixReader.OnAsync(db, fund.TenantId, fund.Id, quarterEnd, cancellationToken),
            settings));
    }

    /// <summary>R23, R25: the cash and the holdings of each account line that is counted, and the amounts the fund is owed. A line that is not
    /// counted, and a holding that had no value, are in no part. The check of a day reads it too (fund-limits R10).</summary>
    internal static async Task<FundAssetsOfDay> AssetsAsync(
        IApplicationDbContext db, FundValuation valuation, int moneyDecimals, CancellationToken cancellationToken)
    {
        var assets = valuation.Lines
            .Where(line => line.Side == FundValuationLineSide.Asset && line.Status == FundValuationLineStatus.Counted)
            .OrderBy(line => line.Id)
            .ToLookup(line => line.Kind == FundValuationLineKind.Account);
        var ids = assets[true].Select(line => line.StoredValuationId!.Value).ToList();
        var accounts = await db.StoredValuations.IgnoreQueryFilters().AsNoTracking()
            .Include(row => row.Lines.Where(line => line.Status == ValuationLineStatus.Valued))
            .Where(row => row.TenantId == valuation.TenantId && ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var held = accounts.Values.SelectMany(account => account.Lines).Select(line => line.InstrumentId).Distinct().ToList();
        var instruments = await db.Instruments.IgnoreQueryFilters().AsNoTracking().Include(row => row.AssetCategories)
            .Where(row => row.TenantId == valuation.TenantId && held.Contains(row.Id))
            .ToListAsync(cancellationToken);
        return new FundAssetsOfDay(
            [
                .. assets[true].Select(line =>
                {
                    var account = accounts[line.StoredValuationId!.Value];
                    return new FundAccountValue(
                        account.Currency.Trim(), line.FxRate ?? 1m, account.Cash,
                        [.. account.Lines.Select(holding => new FundHoldingValue(holding.InstrumentId, holding.Value!.Value))]);
                })
            ],
            [.. assets[false].Select(line => line.Value!.Value)],
            [
                .. instruments.Select(row => new FundInstrument(
                    row.Id, row.PublicId, row.Symbol, row.Name, row.IssuerCountry,
                    [.. row.AssetCategories.Select(part => new AssetCategoryInput(part.Category, part.Percent))], row.AssetCategoryNote))
            ],
            valuation.Complete,
            moneyDecimals);
    }
}
