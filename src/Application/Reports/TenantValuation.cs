using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// Report-batches R6, funds-under-management-report R25: a report of the firm for a period is made only once a
/// valuation run of the Tenant that has ended has a through date on or after its last day. It reads the runs and no
/// account.
/// </summary>
public static class TenantValuation
{
    public static async Task EnsureValuedThroughAsync(IApplicationDbContext db, int tenantId, DateOnly to, CancellationToken cancellationToken)
    {
        var valued = await db.ValuationRuns.AsNoTracking()
            .AnyAsync(run => run.TenantId == tenantId && run.CompletedAt != null && run.ThroughDate >= to, cancellationToken);
        if (!valued)
        {
            var text = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            throw new ValidationException([new ValidationFailure("to", $"The accounts of the firm are not valued through {text} yet.")]);
        }
    }
}
