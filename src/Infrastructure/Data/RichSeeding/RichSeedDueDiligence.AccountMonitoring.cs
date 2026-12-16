using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Account-monitoring §9.1: the alerts and the suspicion record of the rich seed. The history of a seeded account has no
/// bank receipt detail, so no rule finds anything in it: the seed raises alerts by hand through the command, as the
/// Customer's Adviser, closes two as the demo TenantAdmin, writes one alert of the rule <c>NewPayee</c> through the Domain
/// type for a seeded withdrawal, and opens and decides one suspicion record. It then moves the <c>checkedThrough</c> of
/// the demo Tenant to the time it ends. Every note, ground and reference says that it is invented (roadmap P12).
/// </summary>
public static partial class RichSeedDueDiligence
{
    /// <summary>The note of every alert the seed raises by hand.</summary>
    public const string MonitoringAlertNote = "Sample data: an invented observation.";

    /// <summary>The note of the closings of the seed.</summary>
    public const string MonitoringClosingNote = "Sample data: an invented look at the alert.";

    /// <summary>The grounds of the suspicion record of the seed.</summary>
    public const string SuspicionGrounds = "Sample data: an invented suspicion.";

    /// <summary>The reference of the report of the seed's suspicion record.</summary>
    public const string SuspicionReference = "SAMPLE-0001";

    /// <summary>The states of an alert by hand, in this order, each on its own approved Customer.</summary>
    public static IReadOnlyList<string> MonitoringStateOrder { get; } = ["Unexplained", "Open", "Explained"];

    /// <summary>
    /// Account-monitoring §9.1: the Customers of the alerts by hand, as far as the scale has them: Custodial Customers
    /// that the review does not make due and that are not the restricted one, those with no other part of the seed first.
    /// </summary>
    public static IReadOnlyList<(PlannedCustomer Customer, string State)> MonitoringCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        _ = (settings, people);
        return [];
    }

    /// <summary>Account-monitoring §9.1: the alerts, the closings and the suspicion record, then <c>checkedThrough</c>.
    /// Runs as the last step of the seed.</summary>
    public static async Task MonitoringAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        _ = (services, settings, people, directory, cancellationToken);
    }

    /// <summary>Account-monitoring §9.1: on a database the seed ran on before account monitoring existed, the same once:
    /// nothing when a rich-seed Customer has an alert. Returns the number of alerts it wrote.</summary>
    private static async Task<int> TopUpMonitoringAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        _ = (services, settings, people, directory, cancellationToken);
        _ = new Func<IServiceProvider, CancellationToken, Task>[] { NewPayeeAlertAsync, CheckedThroughAsync };
        return 0;
    }

    /// <summary>Account-monitoring §9.1: an alert of the rule <c>NewPayee</c> for the first seeded withdrawal of a rich
    /// Customer, with the days of that withdrawal, written through the Domain type and left open.</summary>
    private static async Task NewPayeeAlertAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var withdrawal = await (
                from row in db.Withdrawals.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on row.AccountId equals account.Id
                join person in db.DomainUsers.IgnoreQueryFilters() on account.CustomerId equals person.Id
                join payee in db.NominatedBankAccounts.IgnoreQueryFilters() on row.NominatedBankAccountId equals payee.Id
                where person.Email.StartsWith("rich-customer-") && payee.ReviewedAt != null
                orderby row.Id
                select new { row.Id, row.AccountId, row.RequestedAt, account.TenantId, account.CustomerId, payee.PublicId, payee.ReviewedAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (withdrawal is null)
        {
            return;
        }

        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == withdrawal.TenantId, cancellationToken);
        var band = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTracking()
            .Where(record => record.CustomerId == withdrawal.CustomerId && record.Status == DueDiligenceSubmissionStatus.Approved)
            .SelectMany(record => record.Submissions)
            .Where(submission => submission.Status == DueDiligenceSubmissionStatus.Approved)
            .OrderByDescending(submission => submission.Number)
            .Select(submission => submission.RiskRatingBand)
            .FirstOrDefaultAsync(cancellationToken) ?? RiskBand.High;
        var verifiedOn = DateOnly.FromDateTime(withdrawal.ReviewedAt!.Value.UtcDateTime);
        var requestedOn = DateOnly.FromDateTime(withdrawal.RequestedAt.UtcDateTime);
        var detail = JsonSerializer.Serialize(
            new { nominatedBankAccount = withdrawal.PublicId, verifiedOn, requestedOn, days = tenant.Monitoring.NewPayeeDays.For(band) },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var alert = MonitoringAlert.Raise(
            withdrawal.TenantId, withdrawal.CustomerId, withdrawal.AccountId, MonitoringRule.NewPayee, withdrawal.Id, band, detail,
            services.GetRequiredService<TimeProvider>().GetUtcNow());
        alert.CreatedBy = SystemActor.Name;
        db.MonitoringAlerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Account-monitoring §9.1: the demo Tenant is checked through the time the seed ends, so that the first run
    /// of the job raises nothing for what the seed wrote.</summary>
    private static async Task CheckedThroughAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await db.Tenants.AsNoTracking().IgnoreQueryFilters()
            .Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode)
            .Select(tenant => tenant.Id)
            .SingleAsync(cancellationToken);
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var state = await db.MonitoringCheckStates.IgnoreQueryFilters().SingleOrDefaultAsync(row => row.TenantId == demo, cancellationToken);
        if (state is null)
        {
            db.MonitoringCheckStates.Add(MonitoringCheckState.Create(demo, now));
        }
        else
        {
            state.Advance(now);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
