using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R20: what a run of the job did: the records it checked, the reasons it wrote and the
/// records whose check failed.</summary>
public sealed record ReviewRunOutcome(int Checked, int Written, int Failed);

/// <summary>
/// Due-diligence-review R20: the job <c>due-diligence-review</c>. For each Tenant that is not disabled, one after
/// another, it checks every approved record of a Customer who is not Disabled. A failure for one record is logged with
/// the Customer's PublicId and does not stop the next. It logs ids and counts only (R44).
/// </summary>
public class RunReviewChecks(
    IApplicationDbContext db,
    ReviewChecks checks,
    TimeProvider time,
    ILogger<RunReviewChecks> logger)
{
    public async Task<ReviewRunOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.IsActive)
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new { tenant.Id, tenant.PublicId })
            .ToListAsync(cancellationToken);
        int done = 0, written = 0, failed = 0;
        foreach (var tenant in tenants)
        {
            var records = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
                .Where(record => record.TenantId == tenant.Id && record.Status == DueDiligenceSubmissionStatus.Approved)
                .Join(db.Users.IgnoreQueryFilters(), record => record.CustomerId, user => user.Id,
                    (record, user) => new { record.Id, Customer = user.PublicId, user.Status })
                .Where(row => row.Status != UserStatus.Disabled)
                .OrderBy(row => row.Id)
                .Select(row => new { row.Id, row.Customer })
                .ToListAsync(cancellationToken);
            int tenantWritten = 0, tenantFailed = 0;
            foreach (var record in records)
            {
                try
                {
                    tenantWritten += (await checks.CheckAsync(record.Id, time.GetUtcNow(), cancellationToken)).Count;
                    done++;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    tenantFailed++;
                    logger.LogError(
                        "The review check of the record of customer {CustomerId} failed with {FailureType}; the run goes on.",
                        record.Customer, exception.GetType().Name);
                }
                finally
                {
                    db.ClearTrackedChanges();
                }
            }

            written += tenantWritten;
            failed += tenantFailed;
            logger.LogInformation(
                "The review check of tenant {TenantId} checked {Records} record(s) and wrote {Reasons} reason(s).",
                tenant.PublicId, records.Count - tenantFailed, tenantWritten);
        }

        return new ReviewRunOutcome(done, written, failed);
    }
}
