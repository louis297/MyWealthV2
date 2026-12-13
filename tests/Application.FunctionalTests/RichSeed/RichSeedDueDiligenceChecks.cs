using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// due-diligence-decision §9.1: the records of the rich seed's Customers.
internal static class RichSeedDueDiligenceChecks
{
    internal static async Task Run_GivesEveryRichCustomerWithACustodialAccountAnApprovedRecord_ByTheirAdviserAndTheTenantAdmin()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customers = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .Where(person => person.Email.StartsWith("rich-customer-")
                && db.Accounts.Any(account => account.CustomerId == person.Id && account.CustodyMode == CustodyMode.Custodial))
            .ToListAsync();
        customers.ShouldNotBeEmpty();
        var tenantAdmin = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
            .SingleAsync(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail);

        foreach (var customer in customers)
        {
            var record = await db.DueDiligenceRecords.AsNoTracking().IgnoreQueryFilters()
                .Include(row => row.Submissions)
                .SingleOrDefaultAsync(row => row.CustomerId == customer.Id);
            record.ShouldNotBeNull(customer.Email);
            record.Status.ShouldBe(DueDiligenceSubmissionStatus.Approved, customer.Email);
            var approved = record.ApprovedSubmission!;
            approved.SubmittedByUserId.ShouldBe(customer.AdviserId, customer.Email);
            approved.DecidedByUserId.ShouldBe(tenantAdmin.Id, customer.Email);
            approved.RiskRatingReason.ShouldNotBeNullOrWhiteSpace();
        }
    }
}
