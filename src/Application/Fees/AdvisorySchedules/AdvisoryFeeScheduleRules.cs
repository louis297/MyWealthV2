using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Fees.AdvisorySchedules;

/// <summary>The cut-off date, the lookup and the refusals of the advisory fee schedule (advisory-fee-accrual R1, R3,
/// R5, R6).</summary>
internal static class AdvisoryFeeScheduleRules
{
    private const string EffectiveFromField = "EffectiveFrom";

    /// <summary>R5: the cut-off date is today (UTC), for every Tenant and currency.</summary>
    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>
    /// The schedule by PublicId with its bands. TenantAdmin / Adviser: only the current tenant's rows; another
    /// tenant's id is 404 (R1). SystemAdmin may cross tenants.
    /// </summary>
    public static async Task<AdvisoryFeeSchedule> LoadAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid id,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = db.AdvisoryFeeSchedules.Include(schedule => schedule.BandRows).Where(schedule => schedule.PublicId == id);
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        if (currentUser.Role != UserRole.SystemAdmin)
        {
            query = query.Where(schedule => schedule.TenantId == currentUser.TenantId);
        }

        return await query.SingleOrDefaultAsync(cancellationToken) ?? throw new Common.Exceptions.NotFoundException("AdvisoryFeeSchedule", id);
    }

    /// <summary>R6: a row's first day is after today.</summary>
    public static void EnsureAfterToday(DateOnly effectiveFrom, DateOnly today)
    {
        if (effectiveFrom <= today)
        {
            throw new ValidationException([
                new ValidationFailure(EffectiveFromField, $"EffectiveFrom must be after {today:yyyy-MM-dd} (UTC), today.")
            ]);
        }
    }

    /// <summary>R3: at most one row per Tenant, currency and first day.</summary>
    public static async Task EnsureDateFreeAsync(
        IApplicationDbContext db,
        int tenantId,
        string currency,
        DateOnly effectiveFrom,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        var taken = await db.AdvisoryFeeSchedules.AnyAsync(
            schedule => schedule.TenantId == tenantId
                        && schedule.Currency == currency
                        && schedule.EffectiveFrom == effectiveFrom
                        && (exceptId == null || schedule.Id != exceptId),
            cancellationToken);
        if (taken)
        {
            throw new ValidationException([
                new ValidationFailure(EffectiveFromField, "A schedule for this currency already starts on this date.")
            ]);
        }
    }
}
