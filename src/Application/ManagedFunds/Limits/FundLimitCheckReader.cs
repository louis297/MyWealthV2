using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Limits;

/// <summary>Fund-limits R9: what the check of a day rests on, from rows that are stored when it is worked out: the fund valuation of the day with
/// the stored valuations it names, the register, and the asset categories, the target mix and the tax settings as they are now.</summary>
internal sealed class FundLimitCheckReader(IApplicationDbContext db, ICurrencyCatalog currencies)
{
    /// <summary>The check of <paramref name="day"/>, with the net asset value of the day for a breach that it opens.</summary>
    public async Task<(FundLimitCheck Check, decimal NetAssetValue)> ReadAsync(
        ManagedFund fund, DateOnly day, int runId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var valuation = await db.FundValuations.IgnoreQueryFilters().AsNoTracking().Include(row => row.Lines)
            .SingleAsync(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == day, cancellationToken);
        var target = await FundTargetInvestmentMixReader.OnAsync(db, fund.TenantId, fund.Id, day, cancellationToken);
        var settings = await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken);

        // R10: the mix of fund-update R23, and only for a day that has a range to check.
        var mix = target is { Limits.Count: > 0 } && valuation.Complete
            ? FundAssetMix.Of(await FundUpdateFiguresReader.AssetsAsync(
                db, valuation, currencies.TryGet(fund.BaseCurrency.Trim())?.DecimalPlaces ?? 2, cancellationToken))
            : null;
        var investors = await InvestorsAsync(db, fund, day, cancellationToken);
        return (FundLimitCheck.Of(fund, valuation, target, mix, investors, settings?.IsTaxedOn(day) ?? false, runId, now), valuation.NetAssetValue);
    }

    /// <summary>R3, R11: the investors at the end of <paramref name="day"/>.</summary>
    public static async Task<FundInvestorCount> InvestorsAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly day, CancellationToken cancellationToken)
    {
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date <= day)
            .ToListAsync(cancellationToken);
        var accounts = lines.Select(line => line.AccountId).Distinct().ToList();
        var customers = await db.Accounts.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && accounts.Contains(row.Id))
            .Select(row => new { row.Id, row.CustomerId })
            .ToDictionaryAsync(row => row.Id, row => row.CustomerId!.Value, cancellationToken);
        return FundInvestorCount.Of(lines, customers, day);
    }
}
