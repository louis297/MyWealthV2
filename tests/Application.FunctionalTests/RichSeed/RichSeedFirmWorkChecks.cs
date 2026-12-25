using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R24, R25, §9: the firm's own work in tenant demo.
internal static class RichSeedFirmWorkChecks
{
    internal static async Task Run_LeavesMigrationBatchesDraftSubmittedAndCancelled()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.MigrationBatches.AsNoTracking().Where(row => Demo(db).Contains(row.TenantId)).Select(row => row.Status).Distinct().ToListAsync())
            .Order().ShouldBe([MigrationBatchStatus.Draft, MigrationBatchStatus.Submitted, MigrationBatchStatus.Cancelled]);
    }

    internal static async Task Run_LeavesACorporateActionAnnouncedByHand_AndOneCancelled()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail && Demo(db).Contains(person.TenantId!.Value))
            .Select(person => person.IdentityUserId)
            .SingleAsync();
        var statuses = await db.CorporateActions.AsNoTracking()
            .Where(row => Demo(db).Contains(row.TenantId) && row.CreatedBy == tenantAdmin)
            .Select(row => row.Status)
            .ToListAsync();
        statuses.ShouldContain(CorporateActionStatus.Announced);
        statuses.ShouldContain(CorporateActionStatus.Cancelled);
    }

    internal static async Task Run_RequestsThreeReports_AndSchedulesOne()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.ReportExecutions.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId))).ShouldBeGreaterThanOrEqualTo(3);
        (await db.ReportSchedules.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId))).ShouldBeGreaterThanOrEqualTo(1);
    }

    // rich-demo-seed R31 (report-batches R36): the statement turned on for the Customer of the first Custodial account,
    // and one schedule of the statement for every Customer, both by the demo TenantAdmin; trade-confirmation R35: the
    // Trade Confirmation turned on for the same Customer.
    internal static async Task Run_TurnsTheStatementOnForOneCustomer_AndSchedulesItForEveryCustomer()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenantAdmin = await db.DomainUsers.AsNoTracking()
            .Where(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail && Demo(db).Contains(person.TenantId!.Value))
            .Select(person => person.IdentityUserId)
            .SingleAsync();
        var statement = await db.Reports.AsNoTracking().Where(row => row.Code == "customer-statement").Select(row => row.Id).SingleAsync();
        var firstCustomer = await db.Accounts.AsNoTracking()
            .Where(account => Demo(db).Contains(account.TenantId) && account.CustodyMode == CustodyMode.Custodial
                              && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .OrderBy(account => account.Id)
            .Select(account => account.CustomerId!.Value)
            .FirstAsync();

        // Trade-confirmation R35: the Trade Confirmation on for the same Customer.
        var confirmation = await db.Reports.AsNoTracking().Where(row => row.Code == "customer-trade-confirmation").Select(row => row.Id).SingleAsync();
        var choices = await db.CustomerAutomaticReports.AsNoTracking().Where(row => Demo(db).Contains(row.TenantId)).ToListAsync();
        choices.Select(row => (row.CustomerId, row.ReportId, row.Enabled, row.CreatedBy)).ShouldBe(
            [(firstCustomer, statement, true, tenantAdmin), (firstCustomer, confirmation, true, tenantAdmin)], ignoreOrder: true);

        var schedules = await db.ReportSchedules.AsNoTracking()
            .Where(row => Demo(db).Contains(row.TenantId) && row.EveryCustomer)
            .ToListAsync();
        schedules.Select(row => (row.ReportId, row.ParametersJson, row.Cron, row.IsActive, row.CreatedBy))
            .ShouldBe([(statement, """{"period":"LastQuarter"}""", "0 9 3 1,4,7,10 *", true, tenantAdmin)]);
    }

    internal static async Task Run_ClosesACustodialAccountWithAnAccountClosure()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.AccountClosures.AsNoTracking()
                .AnyAsync(row => db.Accounts.Any(account => account.Id == row.AccountId && account.CustodyMode == CustodyMode.Custodial
                    && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))))
            .ShouldBeTrue();
    }

    internal static async Task Run_ReconcilesEachClientMoneyAndSafekeepingAccount()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clientMoney = await db.ClientMoneyAccounts.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId) && row.IsActive);
        var safekeeping = await db.SafekeepingAccounts.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId) && row.IsActive);
        clientMoney.ShouldBeGreaterThan(0);
        (await db.BankReconciliations.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId))).ShouldBeGreaterThanOrEqualTo(clientMoney);
        (await db.CustodianReconciliations.AsNoTracking().CountAsync(row => Demo(db).Contains(row.TenantId))).ShouldBeGreaterThanOrEqualTo(safekeeping);
    }

    private static IQueryable<int> Demo(ApplicationDbContext db) =>
        db.Tenants.Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode).Select(tenant => tenant.Id);
}
