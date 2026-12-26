using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The one place the price of a unit is worked out (docs/features/fund-units.md §7).</summary>
public interface IPriceFundDay
{
    /// <summary>R18: whether the register of the fund differs from the holdings of its unit, read in a database transaction of
    /// its own, before the one of the day. None when no price is worked out for <paramref name="day"/>: the fund has no unit,
    /// or the day is not a pricing day.</summary>
    Task<bool?> RegisterDiffersAsync(int tenantId, int managedFundId, DateOnly day, CancellationToken cancellationToken);

    /// <summary>R12: whether <paramref name="day"/> is a pricing day of a fund with a unit.</summary>
    Task<bool> IsPricingDayAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken);

    /// <summary>R20 to R25, R33: settles the day of <paramref name="valuation"/>, which is stored, for a fund with a unit,
    /// inside the database transaction of the day and under the lock on the fund. Returns the record it stored, or none on a
    /// day that is not a pricing day.</summary>
    Task<UnitPrice?> PriceAsync(
        ManagedFund fund, FundValuation valuation, bool registerDiffers, DateTimeOffset at, CancellationToken cancellationToken);
}

/// <summary>Fund-units R20 to R25 and R33. Reads the units on issue, the settings of the day, the last published price and whether
/// an application waits for the day (fund-dealing R33), and nothing of the ledger. Reads ignore the tenant filter and name the Tenant themselves.</summary>
public sealed class PriceFundDay(IApplicationDbContext db, ICheckUnitRegister register, IPublishUnitPrice publish) : IPriceFundDay
{
    public async Task<bool?> RegisterDiffersAsync(int tenantId, int managedFundId, DateOnly day, CancellationToken cancellationToken)
    {
        if (await SettingsAsync(tenantId, managedFundId, day, cancellationToken) is not { } settings || !settings.IsPricingDay(day))
        {
            return null;
        }

        var rows = await register.CheckAsync(tenantId, managedFundId, accountId: null, cancellationToken);
        return rows.Any(row => row.Differences.Count > 0);
    }

    public async Task<bool> IsPricingDayAsync(ManagedFund fund, DateOnly day, CancellationToken cancellationToken) =>
        fund.HasUnit && await SettingsAsync(fund.TenantId, fund.Id, day, cancellationToken) is { } settings && settings.IsPricingDay(day);

    public async Task<UnitPrice?> PriceAsync(
        ManagedFund fund, FundValuation valuation, bool registerDiffers, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var day = valuation.Date;
        var settings = await SettingsAsync(fund.TenantId, fund.Id, day, cancellationToken)
                       ?? throw new InvalidOperationException($"Managed fund {fund.PublicId} has a unit and no row of pricing settings.");
        if (!settings.IsPricingDay(day))
        {
            fund.MarkPriced(day);
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        // R21: a line dated the day itself was dealt at the price of the day, so it counts from the next day on.
        var before = day.AddDays(-1);
        var lines = await db.UnitRegisterLines.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date <= before)
            .ToListAsync(cancellationToken);
        var previous = await db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == UnitPriceStatus.Published
                          && row.Date < day)
            .OrderByDescending(row => row.Date)
            .FirstOrDefaultAsync(cancellationToken);
        var applicationsWait = await db.DealingInstructions.IgnoreQueryFilters()
            .AnyAsync(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.PricingDay == day
                             && row.Kind == DealingInstructionKind.Application && row.Status == DealingInstructionStatus.Waiting,
                cancellationToken);
        var price = UnitPrice.WorkOut(
            fund, valuation, UnitRegister.OnIssue(lines, before), settings, previous, registerDiffers, at, applicationsWait);
        price.CreatedBy = SystemActor.Name;
        db.UnitPrices.Add(price);
        if (price.Status == UnitPriceStatus.Published)
        {
            await publish.PublishAsync(fund, price, cancellationToken);
        }
        else
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return price;
    }

    /// <summary>R10: the row of the day; none on a fund with no unit.</summary>
    private async Task<UnitPricingSettings?> SettingsAsync(int tenantId, int managedFundId, DateOnly day, CancellationToken cancellationToken)
    {
        var rows = await db.UnitPricingSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == tenantId && row.ManagedFundId == managedFundId)
            .ToListAsync(cancellationToken);
        return rows.Count == 0 ? null : UnitPricingSettings.On(rows, day);
    }
}
