using MyWealthV2.Application.AdvisoryFees.Accruals;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.Disclosure;

/// <summary>
/// Advice-disclosure §7: what the reads and the gate of disclosure stand on. Every query names the Tenant; the tenant filter is
/// not relied on, because a SystemAdmin has no Tenant.
/// </summary>
internal static class DisclosureReader
{
    /// <summary>R5: every version of the disclosure statement of a Tenant, the first one first. The last is the current one.</summary>
    public static async Task<IReadOnlyList<DisclosureStatementVersion>> StatementVersionsAsync(
        IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        await db.DisclosureStatementVersions.IgnoreQueryFilters().AsNoTracking()
            .Include(version => version.Sections)
            .Where(version => version.TenantId == tenantId)
            .OrderBy(version => version.Number)
            .ToListAsync(cancellationToken);

    /// <summary>R12: for each currency of the Tenant the advisory fee schedule that applies on <paramref name="day"/>.</summary>
    public static async Task<IReadOnlyList<AdvisoryFeeRatesOfDayDto>> FeeRatesAsync(
        IApplicationDbContext db, int tenantId, DateOnly day, CancellationToken cancellationToken) =>
        (await AdvisoryFeeScheduleReader.OfTenantAsync(db, tenantId, null, cancellationToken))
        .GroupBy(schedule => schedule.Currency)
        .Select(schedules => AdvisoryFeeScheduleReader.InEffect(schedules, day))
        .OfType<AdvisoryFeeSchedule>()
        .OrderBy(schedule => schedule.Currency, StringComparer.Ordinal)
        .Select(schedule => new AdvisoryFeeRatesOfDayDto(
            schedule.Currency, schedule.EffectiveFrom, AdvisoryFeeScheduleReader.Bands(schedule)))
        .ToList();
}
