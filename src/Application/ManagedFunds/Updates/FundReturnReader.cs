using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Updates;

/// <summary>Fund-update R9 to R15: what the returns of a fund rest on, read once. Every query names the Tenant of the fund: a SystemAdmin
/// and the <c>worker</c> read it too.</summary>
internal static class FundReturnReader
{
    /// <summary>The published prices, the attributions, the applied tax quarters and the decided pricing errors through
    /// <paramref name="through"/>. The attributions are read without their lines: no line of an Account is in a return (R13).</summary>
    public static async Task<FundReturnInputs> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly through, CancellationToken cancellationToken)
    {
        var prices = await PublishedOf(db, fund)
            .Where(price => price.Date <= through)
            .Select(price => new { price.Date, price.Price })
            .ToListAsync(cancellationToken);
        var errors = await (
                from error in db.PricingErrors.IgnoreQueryFilters().AsNoTracking()
                where error.TenantId == fund.TenantId && error.ManagedFundId == fund.Id && DecidedPricingError.Decided.Contains(error.Status)
                from day in error.Days
                where day.Date <= through
                select new DecidedPricingError(day.Date, day.PublishedPrice, day.CorrectPrice, day.ErrorPercent, error.Status))
            .ToListAsync(cancellationToken);
        return new FundReturnInputs(
            FundPriceSeries.Of(prices.Select(price => new FundPriceOfDay(price.Date, price.Price!.Value))),
            await TaxAsync(db, fund, through, cancellationToken),
            errors);
    }

    /// <summary>R3: the first price day of the fund; none for a fund with no unit or no published price yet.</summary>
    public static Task<DateOnly?> FirstPriceDayAsync(IApplicationDbContext db, ManagedFund fund, CancellationToken cancellationToken) =>
        PublishedOf(db, fund).MinAsync(price => (DateOnly?)price.Date, cancellationToken);

    private static IQueryable<UnitPrice> PublishedOf(IApplicationDbContext db, ManagedFund fund) =>
        db.UnitPrices.IgnoreQueryFilters().AsNoTracking()
            .Where(price => price.TenantId == fund.TenantId && price.ManagedFundId == fund.Id && price.Status == UnitPriceStatus.Published);

    private static async Task<FundTaxHistory?> TaxAsync(
        IApplicationDbContext db, ManagedFund fund, DateOnly through, CancellationToken cancellationToken)
    {
        if (await FundTaxSettingsReader.Of(db, fund).Select(row => (DateOnly?)row.MultiRatePieFrom).SingleOrDefaultAsync(cancellationToken) is not { } pieFrom)
        {
            return null;
        }

        var days = await db.FundAttributions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date <= through)
            .Select(row => new AttributedDay(row.Date, row.UnitsOnIssue, row.TaxableAmount, row.ImputationCredits, row.ForeignTaxCredits, row.Complete))
            .ToListAsync(cancellationToken);
        var quarters = await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Status == FundTaxQuarterStatus.Applied
                          && row.AppliedDay <= through)
            .Select(row => new AppliedTaxQuarter(row.To, row.AppliedDay!.Value, row.Price!.Value))
            .ToListAsync(cancellationToken);
        return new FundTaxHistory(pieFrom, fund.AttributedThrough, days, quarters);
    }
}
