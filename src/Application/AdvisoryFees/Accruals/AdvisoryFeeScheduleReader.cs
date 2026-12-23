using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Fees.TradeSchedules;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdvisoryFees.Accruals;

/// <summary>The advisory fee schedules of a Tenant as the reads show them (advisory-fee-accrual R27; advice-disclosure
/// R12).</summary>
internal static class AdvisoryFeeScheduleReader
{
    /// <summary>The schedules of the Tenant with their bands, the earliest first day first: of
    /// <paramref name="currency"/>, or of every currency when it is null.</summary>
    public static async Task<IReadOnlyList<AdvisoryFeeSchedule>> OfTenantAsync(
        IApplicationDbContext db, int tenantId, string? currency, CancellationToken cancellationToken) =>
        await db.AdvisoryFeeSchedules.IgnoreQueryFilters().AsNoTracking()
            .Include(schedule => schedule.BandRows)
            .Where(schedule => schedule.TenantId == tenantId && (currency == null || schedule.Currency == currency))
            .OrderBy(schedule => schedule.EffectiveFrom)
            .ToListAsync(cancellationToken);

    /// <summary>The one of the <paramref name="schedules"/> of a currency that applies on <paramref name="day"/>, or
    /// null.</summary>
    public static AdvisoryFeeSchedule? InEffect(IEnumerable<AdvisoryFeeSchedule> schedules, DateOnly day) =>
        schedules.Where(schedule => schedule.IsInEffect(day)).MaxBy(schedule => schedule.EffectiveFrom);

    public static IReadOnlyList<FeeBandDto> Bands(AdvisoryFeeSchedule schedule) =>
        schedule.Bands.Select(band => new FeeBandDto(band.From, band.RatePercent)).ToList();
}
