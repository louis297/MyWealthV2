using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Reports;
using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The Customers of a report batch (docs/features/report-batches.md R7): every Customer of the Tenant, whatever their
/// status, for whom the report is on as an automatic report (R31), and who has a Custodial account expected on at least
/// one day from <c>from</c> to <c>to</c> (valuation-history R6), in the order the Customers were created. It names the
/// Tenant itself, so that a <c>worker</c> job can call it.
/// </summary>
public sealed class BatchCustomers(IApplicationDbContext db)
{
    public async Task<IReadOnlyList<BatchCustomer>> ForAsync(
        int tenantId, int reportId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // An account is expected from its first day, the UTC date it was opened, and a Closed one through the UTC day its
        // latest completed closure completed (ValuationDays). It is expected on a day of the period when its first day is
        // on or before to, and it has no last day or its last day is on or after from.
        var fromStart = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var afterTo = LedgerDay.End(to);

        var customers = db.Users.IgnoreQueryFilters()
            .Where(user => user.TenantId == tenantId && user.Role == UserRole.Customer);

        // R31: on by a stored choice, or by the default when there is none.
        var choices = db.CustomerAutomaticReports.IgnoreQueryFilters()
            .Where(choice => choice.TenantId == tenantId && choice.ReportId == reportId);
        customers = AutomaticReports.DefaultEnabled
            ? customers.Where(user => !choices.Any(choice => choice.CustomerId == user.Id && !choice.Enabled))
            : customers.Where(user => choices.Any(choice => choice.CustomerId == user.Id && choice.Enabled));

        var closures = db.AccountClosures.IgnoreQueryFilters()
            .Where(closure => closure.TenantId == tenantId && closure.Status == AccountClosureStatus.Completed);
        var expected = db.Accounts.IgnoreQueryFilters()
            .Where(account => account.TenantId == tenantId
                              && account.CustodyMode == CustodyMode.Custodial
                              && account.Created < afterTo
                              && (account.Status != AccountStatus.Closed
                                  || !closures.Any(closure => closure.AccountId == account.Id)
                                  || closures.Any(closure => closure.AccountId == account.Id && closure.CompletedAt >= fromStart)));

        return await customers
            .Where(user => expected.Any(account => account.CustomerId == user.Id))
            .OrderBy(user => user.Created)
            .ThenBy(user => user.Id)
            .Select(user => new BatchCustomer(user.Id, user.PublicId))
            .ToListAsync(cancellationToken);
    }
}

/// <summary>A Customer of a batch: the internal id and the PublicId.</summary>
public sealed record BatchCustomer(int Id, Guid PublicId);
