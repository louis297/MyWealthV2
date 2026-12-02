using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

// rich-demo-seed R24, R25: the requests on Custodial accounts, each in every status a person can set.
internal static class RichSeedRequestsChecks
{
    internal static async Task Run_LeavesBankAccountChecksInEachStatus()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var statuses = await db.NominatedBankAccounts.AsNoTracking()
            .Where(row => db.DomainUsers.Any(person => person.Id == row.CustomerId && person.Email.StartsWith("rich-customer-")))
            .Select(row => row.Status)
            .Distinct()
            .ToListAsync();
        statuses.Order().ShouldBe([
            NominatedBankAccountStatus.Pending, NominatedBankAccountStatus.Verified,
            NominatedBankAccountStatus.Rejected, NominatedBankAccountStatus.Removed
        ]);
    }

    internal static async Task Run_LeavesWithdrawalsInEachStatus_RequestedByAnAdviser_DecidedByTheTenantAdmin()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.Withdrawals.AsNoTracking()
            .Where(row => RichAccounts(db).Contains(row.AccountId))
            .Select(row => new { row.Status, row.RequestedByUserId, row.DecisionByUserId })
            .ToListAsync();
        rows.Select(row => row.Status).Distinct().Order().ShouldBe([
            WithdrawalStatus.Requested, WithdrawalStatus.Approved, WithdrawalStatus.Rejected, WithdrawalStatus.Cancelled
        ]);
        var advisers = await IdsAsync(db, UserRole.Adviser);
        var tenantAdmin = await IdOfAsync(db, DevelopmentIdentitySeeder.TenantAdminEmail);
        rows.ShouldAllBe(row => advisers.Contains(row.RequestedByUserId));
        rows.Where(row => row.Status is WithdrawalStatus.Approved or WithdrawalStatus.Rejected)
            .ShouldAllBe(row => row.DecisionByUserId == tenantAdmin);
    }

    internal static async Task Run_LeavesAdjustmentsInEachStatus_ApprovedByTheSecondTenantAdmin()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var rows = await db.AdjustmentRequests.AsNoTracking()
            .Where(row => RichAccounts(db).Contains(row.AccountId))
            .Select(row => new { row.Status, row.RequestedByUserId, row.DecisionByUserId })
            .ToListAsync();
        rows.Select(row => row.Status).Distinct().Order().ShouldBe([
            AdjustmentRequestStatus.Requested, AdjustmentRequestStatus.Approved,
            AdjustmentRequestStatus.Rejected, AdjustmentRequestStatus.Cancelled
        ]);
        var first = await IdOfAsync(db, DevelopmentIdentitySeeder.TenantAdminEmail);
        var second = await IdOfAsync(db, DevelopmentIdentitySeeder.DemoSecondTenantAdminEmail);
        rows.ShouldAllBe(row => row.RequestedByUserId == first);
        rows.Where(row => row.Status is AdjustmentRequestStatus.Approved or AdjustmentRequestStatus.Rejected)
            .ShouldAllBe(row => row.DecisionByUserId == second);
    }

    internal static async Task Run_LeavesInKindTransfersInEachStatus()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var statuses = await db.InKindTransfers.AsNoTracking()
            .Where(row => RichAccounts(db).Contains(row.AccountId))
            .Select(row => row.Status)
            .Distinct()
            .ToListAsync();
        statuses.Order().ShouldBe([
            InKindTransferStatus.Requested, InKindTransferStatus.Approved,
            InKindTransferStatus.Rejected, InKindTransferStatus.Cancelled
        ]);
    }

    private static IQueryable<int> RichAccounts(ApplicationDbContext db) =>
        db.Accounts.Where(account => account.CustodyMode == CustodyMode.Custodial
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.Email.StartsWith("rich-customer-")))
            .Select(account => account.Id);

    private static Task<List<int>> IdsAsync(ApplicationDbContext db, UserRole role) =>
        db.DomainUsers.AsNoTracking().Where(person => person.Role == role).Select(person => person.Id).ToListAsync();

    private static Task<int> IdOfAsync(ApplicationDbContext db, string email) =>
        db.DomainUsers.AsNoTracking()
            .Where(person => person.Email == email
                && db.Tenants.Any(tenant => tenant.Id == person.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(person => person.Id)
            .SingleAsync();
}
