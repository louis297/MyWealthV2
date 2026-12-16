using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AccountMonitoring;
using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Accounts;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>The monitoring check of a Tenant run straight through its service with a clock the test sets, and the
/// state the check reads and writes (account-monitoring R17 to R20).</summary>
internal static class MonitoringDb
{
    /// <summary>Runs the monitoring check of <paramref name="tenantId"/>, started at <paramref name="now"/> (the current
    /// time when null).</summary>
    public static async Task<MonitoringCheckOutcome> CheckAsync(int tenantId, DateTimeOffset? now = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<MonitoringChecks>().CheckAsync(tenantId, now ?? DateTimeOffset.UtcNow);
    }

    public static async Task<DateTimeOffset?> CheckedThroughAsync(int tenantId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.MonitoringCheckStates.IgnoreQueryFilters().AsNoTracking()
            .Where(state => state.TenantId == tenantId)
            .Select(state => (DateTimeOffset?)state.CheckedThrough)
            .SingleOrDefaultAsync();
    }

    public static async Task SetCheckedThroughAsync(int tenantId, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var state = await db.MonitoringCheckStates.IgnoreQueryFilters().SingleOrDefaultAsync(row => row.TenantId == tenantId);
        if (state is null)
        {
            db.MonitoringCheckStates.Add(MonitoringCheckState.Create(tenantId, at));
        }
        else
        {
            state.Advance(at);
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Replaces the monitoring settings of <paramref name="tenantId"/>: the starting numbers with
    /// <paramref name="rules"/>, unless <paramref name="settings"/> is given.</summary>
    public static async Task SetMonitoringAsync(int tenantId, IReadOnlyCollection<MonitoringRule>? rules = null, MonitoringSettings? settings = null)
    {
        var starting = MonitoringSettings.Starting;
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().SingleAsync(row => row.Id == tenantId);
        tenant.SetMonitoring(settings ?? MonitoringSettings.Create(
            rules ?? starting.Rules, starting.ExpectedDepositsPercent, starting.InAndOutDays, starting.InAndOutPercent, starting.NewPayeeDays));
        await db.SaveChangesAsync();
    }

    /// <summary>The alerts of the Customer <paramref name="customerPublicId"/>, oldest first.</summary>
    public static async Task<List<MonitoringAlert>> AlertsAsync(Guid customerPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerPublicId);
        return await db.MonitoringAlerts.IgnoreQueryFilters().AsNoTracking()
            .Where(alert => alert.CustomerId == customer.Id)
            .OrderBy(alert => alert.Id)
            .ToListAsync();
    }

    /// <summary>Moves the time a nominated bank account was verified (withdrawals R12).</summary>
    public static async Task SetVerifiedAtAsync(Guid nominatedBankAccountPublicId, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [NominatedBankAccounts] SET [ReviewedAt] = {at} WHERE [PublicId] = {nominatedBankAccountPublicId}");
    }

    /// <summary>Gives the approved submission of a Customer's record another band (due-diligence-decision R20).</summary>
    public static async Task SetBandAsync(Guid customerPublicId, RiskBand band)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerPublicId);
        var name = band.ToString();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [DueDiligenceSubmissions] SET [RiskRatingBand] = {(int)band}, [RiskRatingName] = {name}
            WHERE [RiskRatingBand] IS NOT NULL
              AND [RecordId] IN (SELECT [Id] FROM [DueDiligenceRecords] WHERE [CustomerId] = {customer.Id})
            """);
    }

    /// <summary>A Custodial account of a Customer written straight to the database, past the gate of an approved
    /// record (due-diligence-decision R26), as an account from before that gate is.</summary>
    public static async Task<Guid> InsertCustodialAccountAsync(Guid customerPublicId, string currency = "USD")
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().SingleAsync(user => user.PublicId == customerPublicId);
        var code = await db.Set<Currency>().AsNoTracking().SingleAsync(row => row.Code == currency);
        var account = Account.Create(customer.TenantId!.Value, customer.Id, "From before the gate", AccountType.Brokerage,
            CustodyMode.Custodial, code, DepositReference.Generate(CryptoRandomSymbols.Instance));
        account.CreatedBy = "test";
        db.Accounts.Add(account);
        await db.SaveChangesAsync();
        return account.PublicId;
    }
}
