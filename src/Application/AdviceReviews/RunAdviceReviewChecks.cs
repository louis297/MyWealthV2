using Microsoft.Extensions.Logging;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceReviews;

/// <summary>Advice-review R23: what a run of the job did: the Customers it checked, the reasons it wrote and the Customers whose
/// check failed.</summary>
public sealed record AdviceReviewRunOutcome(int Checked, int Written, int Failed);

/// <summary>
/// Advice-review R23: the job <c>advice-review</c>. For each Tenant that is not disabled, one after another, it checks every
/// Customer who is not Disabled and who has a given advice record or an Active assignment. A failure for one Customer is logged
/// with their PublicId and does not stop the next. It logs ids and counts only (R51).
/// </summary>
public class RunAdviceReviewChecks(
    IApplicationDbContext db,
    AdviceReviewChecks checks,
    TimeProvider time,
    ILogger<RunAdviceReviewChecks> logger)
{
    public async Task<AdviceReviewRunOutcome> RunAsync(CancellationToken cancellationToken = default)
    {
        var tenants = await db.Tenants.IgnoreQueryFilters().AsNoTracking()
            .Where(tenant => tenant.IsActive)
            .OrderBy(tenant => tenant.Id)
            .Select(tenant => new { tenant.Id, tenant.PublicId })
            .ToListAsync(cancellationToken);
        int done = 0, written = 0, failed = 0;
        foreach (var tenant in tenants)
        {
            var customers = await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(user => user.TenantId == tenant.Id
                    && user.Role == UserRole.Customer
                    && user.Status != UserStatus.Disabled
                    && (db.AdviceRecords.IgnoreQueryFilters().Any(record =>
                            record.TenantId == tenant.Id
                            && record.CustomerId == user.Id
                            && record.Status == AdviceRecordStatus.Given)
                        || db.AccountPortfolioAssignments.IgnoreQueryFilters().Any(assignment =>
                            assignment.TenantId == tenant.Id
                            && assignment.Status == AssignmentStatus.Active
                            && db.Accounts.IgnoreQueryFilters().Any(account =>
                                account.Id == assignment.AccountId && account.CustomerId == user.Id))))
                .OrderBy(user => user.Id)
                .Select(user => new { user.Id, user.PublicId })
                .ToListAsync(cancellationToken);
            int tenantWritten = 0, tenantFailed = 0;
            foreach (var customer in customers)
            {
                try
                {
                    tenantWritten += (await checks.CheckAsync(customer.Id, time.GetUtcNow(), cancellationToken)).Count;
                    done++;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    tenantFailed++;
                    logger.LogError(
                        "The advice review check of customer {CustomerId} failed with {FailureType}; the run goes on.",
                        customer.PublicId, exception.GetType().Name);
                }
                finally
                {
                    db.ClearTrackedChanges();
                }
            }

            written += tenantWritten;
            failed += tenantFailed;
            logger.LogInformation(
                "The advice review check of tenant {TenantId} checked {Customers} customer(s) and wrote {Reasons} reason(s).",
                tenant.PublicId, customers.Count - tenantFailed, tenantWritten);
        }

        return new AdviceReviewRunOutcome(done, written, failed);
    }
}
