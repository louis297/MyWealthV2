using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Fees.Income;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>
/// The rows fee income reads, written straight in the database as the advisory fee run would write them
/// (advisory-fee-accrual R13–R16, advisory-fee-collection R4–R11, R22): stored days with their accrual rows, charges
/// at the time they were written, the <c>Fee</c> Transactions that collect them and waivers. Each time is the one the
/// test names, so every figure of fee-income-report §1.1 falls on its day.
/// </summary>
internal static class FeeIncomeDb
{
    /// <summary>Stores every day from <paramref name="first"/> to <paramref name="last"/> with <paramref name="total"/>
    /// and an accrual row of <paramref name="amount"/> for each, at the schedule of the account's currency.</summary>
    public static async Task AccrueAsync(Guid accountId, DateOnly first, DateOnly last, decimal total, decimal amount, bool complete = true)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var scheduleId = await db.AdvisoryFeeSchedules.IgnoreQueryFilters()
            .Where(row => row.TenantId == account.TenantId && row.Currency == account.Currency)
            .OrderByDescending(row => row.EffectiveFrom)
            .Select(row => row.Id)
            .FirstAsync();
        var valuationRun = ValuationRun.Start(account.TenantId, last, ValuationRunTrigger.Scheduled, null, DateTimeOffset.UtcNow);
        valuationRun.CreatedBy = "test";
        db.ValuationRuns.Add(valuationRun);
        await db.SaveChangesAsync();
        var feeRunId = await RunIdAsync(db, account.TenantId);
        var count = last.DayNumber - first.DayNumber + 1;
        var start = first.ToDateTime(TimeOnly.MinValue);
        var unvalued = complete ? 0 : 1;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH [Days] AS (
                SELECT TOP ({count}) DATEADD(day, ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1, CAST({start} AS date)) AS [Day]
                FROM sys.all_objects)
            INSERT INTO [StoredValuations]
                ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
                 [ValuationRunId], [ValuedAt])
            SELECT {account.TenantId}, {account.Id}, [Day], {account.Currency}, {total}, 0, {total}, {complete}, {unvalued},
                   {valuationRun.Id}, SYSDATETIMEOFFSET()
            FROM [Days];

            INSERT INTO [AdvisoryFeeAccruals]
                ([TenantId], [AccountId], [AccrualDate], [StoredValuationId], [Value], [Complete], [AdvisoryFeeScheduleId],
                 [EffectiveRatePercent], [Amount], [AdvisoryFeeRunId], [AccruedAt])
            SELECT [TenantId], [AccountId], [ValuationDate], [Id], [Total], [Complete], {scheduleId}, 1, {amount}, {feeRunId},
                   DATEADD(day, 2, CAST([ValuationDate] AS datetimeoffset))
            FROM [StoredValuations]
            WHERE [ValuationRunId] = {valuationRun.Id};
            """);
    }

    /// <summary>A charge of <paramref name="amount"/> for the days from <paramref name="periodFrom"/> to
    /// <paramref name="periodTo"/>, written at <paramref name="chargedAt"/>.</summary>
    public static async Task<Guid> ChargeAsync(Guid accountId, DateOnly periodFrom, DateOnly periodTo, decimal amount, DateTimeOffset chargedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var runId = await RunIdAsync(db, account.TenantId);
        var chargeId = Guid.NewGuid();
        var days = periodTo.DayNumber - periodFrom.DayNumber + 1;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [AdvisoryFeeCharges]
                ([PublicId], [TenantId], [AccountId], [AdvisoryFeeRunId], [Currency], [PeriodFrom], [PeriodTo], [Days], [AverageValue],
                 [AccruedAmount], [Amount], [ChargedAt], [Created], [CreatedBy], [LastModified], [LastModifiedBy])
            VALUES ({chargeId}, {account.TenantId}, {account.Id}, {runId}, {account.Currency}, {periodFrom.ToDateTime(TimeOnly.MinValue)},
                    {periodTo.ToDateTime(TimeOnly.MinValue)}, {days}, 100000, {amount}, {amount}, {chargedAt}, {chargedAt}, 'test',
                    {chargedAt}, 'test')
            """);
        return chargeId;
    }

    /// <summary>A collection of <paramref name="amount"/> for the charge, booked at <paramref name="bookedAt"/> by the
    /// Domain factory, as the advisory fee run posts it.</summary>
    public static async Task<Guid> CollectAsync(Guid chargeId, decimal amount, DateTimeOffset bookedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var charge = await db.AdvisoryFeeCharges.IgnoreQueryFilters().SingleAsync(row => row.PublicId == chargeId);
        var run = await db.AdvisoryFeeRuns.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == charge.AdvisoryFeeRunId);
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == charge.AccountId);
        var posting = Transaction.PostAdvisoryFee(
            account, 2, charge, amount, bookedAt, TransactionSource.AdvisoryFeeRun(run.PublicId));
        charge.Collect(amount);
        posting.CreatedBy = "test";
        posting.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(posting);
        await db.SaveChangesAsync();
        return posting.PublicId;
    }

    /// <summary>A TenantAdmin of the charge's Tenant gives up what is unpaid at <paramref name="at"/>.</summary>
    public static async Task WaiveAsync(Guid chargeId, DateTimeOffset at)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var charge = await db.AdvisoryFeeCharges.IgnoreQueryFilters().SingleAsync(row => row.PublicId == chargeId);
        var adminId = await db.DomainUsers.IgnoreQueryFilters()
            .Where(user => user.TenantId == charge.TenantId && user.Role == UserRole.TenantAdmin)
            .Select(user => user.Id)
            .FirstAsync();
        charge.Waive(adminId, "Given up for a test", at);
        await db.SaveChangesAsync();
    }

    /// <summary>Moves the account's advisory fee accrued-through date to <paramref name="day"/>, and its valued-through
    /// date with it when that is before.</summary>
    public static async Task SetAccruedThroughAsync(Guid accountId, DateOnly? day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var value = day?.ToDateTime(TimeOnly.MinValue);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE [Accounts]
            SET [ValuedThrough] = CASE WHEN [ValuedThrough] IS NULL OR [ValuedThrough] < {value} THEN {value} ELSE [ValuedThrough] END,
                [AdvisoryFeeAccruedThrough] = {value}
            WHERE [PublicId] = {accountId}
            """);
    }

    /// <summary>A closure of the account in progress since 10:00 UTC of <paramref name="day"/> (account-closure R11).</summary>
    public static async Task ClosingAsync(Guid accountId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var by = await db.DomainUsers.IgnoreQueryFilters()
            .Where(user => user.TenantId == account.TenantId && user.Role == UserRole.TenantAdmin)
            .Select(user => user.Id)
            .FirstAsync();
        var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(10, 0)), TimeSpan.Zero);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency],
                 [CashBalanceAtRequest], [PayoutAmount], [Created], [CreatedBy])
            VALUES ({Guid.NewGuid()}, {account.TenantId}, {account.Id}, 0, 'Closing for a test', {by}, {at}, {account.Currency}, 0, 0, {at},
                    'test')
            """);
    }

    /// <summary>Assigns the Customer to <paramref name="adviserId"/>.</summary>
    public static async Task SetAdviserAsync(int customerId, int adviserId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Users] SET [AdviserId] = {adviserId} WHERE [Id] = {customerId}");
    }

    /// <summary>An advisory fee run of the Tenant with <paramref name="trigger"/> through <paramref name="through"/>,
    /// ended unless <paramref name="ended"/> is false.</summary>
    public static async Task EndedRunAsync(
        int tenantId, DateOnly through, AdvisoryFeeRunTrigger trigger = AdvisoryFeeRunTrigger.Scheduled, bool ended = true)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        int? by = trigger == AdvisoryFeeRunTrigger.Scheduled
            ? null
            : await db.DomainUsers.IgnoreQueryFilters()
                .Where(user => user.TenantId == tenantId && user.Role == UserRole.TenantAdmin)
                .Select(user => (int?)user.Id)
                .FirstAsync();
        var at = new DateTimeOffset(through.AddDays(2).ToDateTime(new TimeOnly(13, 30)), TimeSpan.Zero);
        var run = AdvisoryFeeRun.Start(tenantId, through, trigger, by, at);
        run.CreatedBy = "test";
        if (ended)
        {
            run.Complete(0, 0, 0, 0, at.AddMinutes(1));
        }

        db.AdvisoryFeeRuns.Add(run);
        await db.SaveChangesAsync();
    }

    /// <summary>The fee income of the firm, or of the Customers of one Adviser, as <see cref="IFeeIncome"/> reads it,
    /// with the entries per Adviser for the firm.</summary>
    public static async Task<FeeIncomeRead> ReadAsync(int tenantId, DateOnly from, DateOnly to, int? adviserId = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == tenantId);
        var accounts =
            from account in db.Accounts.IgnoreQueryFilters()
            join customer in db.DomainUsers.IgnoreQueryFilters() on account.CustomerId equals customer.Id
            where account.TenantId == tenantId
                  && account.CustodyMode == CustodyMode.Custodial
                  && (adviserId == null || customer.AdviserId == adviserId)
            select account;
        return await scope.ServiceProvider.GetRequiredService<IFeeIncome>()
            .ForPeriodAsync(tenant, accounts, from, to, adviserId is null, CancellationToken.None);
    }

    /// <summary>The advisory fee run the rows of a test name: one of the Tenant, through a day long before any test's
    /// period, so that it never counts as the run of a period (fee-income-report R25).</summary>
    private static async Task<int> RunIdAsync(ApplicationDbContext db, int tenantId)
    {
        var through = new DateOnly(2020, 1, 1);
        var existing = await db.AdvisoryFeeRuns.IgnoreQueryFilters()
            .Where(row => row.TenantId == tenantId && row.ThroughDate == through)
            .Select(row => (int?)row.Id)
            .FirstOrDefaultAsync();
        if (existing is { } id)
        {
            return id;
        }

        var at = new DateTimeOffset(2020, 1, 2, 13, 30, 0, TimeSpan.Zero);
        var run = AdvisoryFeeRun.Start(tenantId, through, AdvisoryFeeRunTrigger.Scheduled, null, at);
        run.CreatedBy = "test";
        run.Complete(0, 0, 0, 0, at);
        db.AdvisoryFeeRuns.Add(run);
        await db.SaveChangesAsync();
        return run.Id;
    }
}
