using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdvisoryFees;
using MyWealthV2.Application.AdvisoryFees.Runs;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>
/// The state the advisory fee run tests set up straight in the database: schedules from a past day (a caller cannot
/// date one in the past, R6) and stored valuations (the valuation run makes them), and the rows the run stores.
/// </summary>
internal static class AdvisoryFeeDb
{
    /// <summary>A day of §1.1 moved back 364 days, so it keeps its weekday and is long final: Monday 11 January 2027 is
    /// Monday 12 January 2026.</summary>
    public static DateOnly Day(int month, int day) => new DateOnly(2027, month, day).AddDays(-364);

    public static async Task<int> TenantIdAsync(Guid tenantPublicId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Tenants.IgnoreQueryFilters().Where(row => row.PublicId == tenantPublicId).Select(row => row.Id).SingleAsync();
    }

    /// <summary>A schedule from <paramref name="effectiveFrom"/>, written as a row through the domain factory.</summary>
    public static async Task<Guid> InsertScheduleAsync(int tenantId, string currency, DateOnly effectiveFrom, params FeeBand[] bands)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var catalog = scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>().TryGet(currency)!;
        var schedule = AdvisoryFeeSchedule.Create(tenantId, catalog, effectiveFrom, bands, effectiveFrom.AddDays(-1));
        schedule.CreatedBy = "test";
        db.AdvisoryFeeSchedules.Add(schedule);
        await db.SaveChangesAsync();
        return schedule.PublicId;
    }

    public static readonly FeeBand[] S1 = [new(0m, 1m), new(500_000m, 0.75m)];

    public static readonly FeeBand[] S2 = [new(0m, 0.9m), new(500_000m, 0.7m), new(1_000_000m, 0.5m)];

    /// <summary>Stores a valuation of every day from <paramref name="first"/> to <paramref name="last"/> with
    /// <paramref name="total"/> (cash alone), incomplete with one unvalued line when <paramref name="complete"/> is
    /// false, by one valuation run. <c>ValuedThrough</c> is not moved.</summary>
    public static async Task StoreAsync(Guid accountId, DateOnly first, DateOnly last, decimal total, bool complete = true)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var run = ValuationRun.Start(account.TenantId, last, ValuationRunTrigger.Scheduled, null, DateTimeOffset.UtcNow);
        run.CreatedBy = "test";
        db.ValuationRuns.Add(run);
        await db.SaveChangesAsync();
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO [StoredValuations]
                    ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
                     [ValuationRunId], [ValuedAt])
                VALUES ({account.TenantId}, {account.Id}, {day.ToDateTime(TimeOnly.MinValue)}, {account.Currency}, {total}, 0, {total},
                        {complete}, {(complete ? 0 : 1)}, {run.Id}, SYSDATETIMEOFFSET())
                """);
        }
    }

    /// <summary>Sets <c>Accounts.ValuedThrough</c>, as if the valuation run had stored the days through it.</summary>
    public static async Task SetValuedThroughAsync(Guid accountId, DateOnly? day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Accounts] SET [ValuedThrough] = {day?.ToDateTime(TimeOnly.MinValue)} WHERE [PublicId] = {accountId}");
    }

    /// <summary>Accrues one account through <paramref name="throughDate"/> with <see cref="IAccountAdvisoryFee"/>, for a
    /// Scheduled run stored for the purpose.</summary>
    public static async Task<AccruedDays> AccrueAsync(Guid accountId, DateOnly throughDate)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var run = AdvisoryFeeRun.Start(account.TenantId, throughDate, AdvisoryFeeRunTrigger.Scheduled, null, DateTimeOffset.UtcNow);
        run.CreatedBy = "test";
        db.AdvisoryFeeRuns.Add(run);
        await db.SaveChangesAsync();
        return await scope.ServiceProvider.GetRequiredService<IAccountAdvisoryFee>()
            .AccrueThroughAsync(account, throughDate, run, CancellationToken.None);
    }

    /// <summary>Runs <see cref="IRunAdvisoryFees"/> for one Tenant, as the daily job or a manual run would.</summary>
    public static async Task<AdvisoryFeeRun> RunAsync(
        int tenantId,
        DateOnly throughDate,
        AdvisoryFeeRunTrigger trigger = AdvisoryFeeRunTrigger.Scheduled,
        int? ranByUserId = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IRunAdvisoryFees>()
            .RunAsync(tenantId, throughDate, trigger, ranByUserId, CancellationToken.None);
    }

    /// <summary>Removes the stored valuation of one day, so the accrual of the account fails on it (R20).</summary>
    public static async Task DeleteStoredAsync(Guid accountId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM [StoredValuations]
            WHERE [ValuationDate] = {day.ToDateTime(TimeOnly.MinValue)}
              AND [AccountId] = (SELECT [Id] FROM [Accounts] WHERE [PublicId] = {accountId})
            """);
    }

    /// <summary>Sets the status of a person straight in the database.</summary>
    public static async Task SetUserStatusAsync(Guid userId, UserStatus status)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Users] SET [Status] = {(int)status} WHERE [PublicId] = {userId}");
    }

    public static async Task<List<AdvisoryFeeAccrual>> RowsAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId).Select(row => row.Id).SingleAsync();
        return await db.AdvisoryFeeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.AccountId == id).OrderBy(row => row.Date).ToListAsync();
    }

    public static async Task<DateOnly?> AccruedThroughAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId)
            .Select(row => row.AdvisoryFeeAccruedThrough).SingleAsync();
    }

    public static async Task<int> ScheduleIdAsync(Guid scheduleId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.AdvisoryFeeSchedules.IgnoreQueryFilters().Where(row => row.PublicId == scheduleId)
            .Select(row => row.Id).SingleAsync();
    }
}
