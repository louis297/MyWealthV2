using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Fee-income-report R25: a report of the fees of the firm for a period is made only once an advisory fee run of the
/// Tenant that has ended has a through date on or after its last day, when the Tenant has an advisory fee schedule in
/// effect by then. It reads the schedules and the runs and no account.
/// </summary>
public static class TenantAdvisoryFee
{
    public static async Task EnsureAccruedThroughAsync(IApplicationDbContext db, int tenantId, DateOnly to, CancellationToken cancellationToken)
    {
        var scheduled = await db.AdvisoryFeeSchedules.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(schedule => schedule.TenantId == tenantId && schedule.EffectiveFrom <= to, cancellationToken);
        if (!scheduled)
        {
            return;
        }

        var accrued = await db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(run => run.TenantId == tenantId
                             && (run.Trigger == AdvisoryFeeRunTrigger.Scheduled || run.Trigger == AdvisoryFeeRunTrigger.Manual)
                             && run.CompletedAt != null
                             && run.ThroughDate >= to,
                cancellationToken);
        if (!accrued)
        {
            var text = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            throw new ValidationException([new ValidationFailure("to", $"The advisory fee of the firm is not accrued through {text} yet.")]);
        }
    }
}
