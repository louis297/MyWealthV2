using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Performance;
using MyWealthV2.Domain.ValueObjects;
using MyWealthV2.Domain.Valuations;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Rows the performance tests write and read directly (account-performance §10): stored valuations with their
/// lines, an advisory fee collection, and the flows of a period as <see cref="IAccountFlows"/> reads them.</summary>
internal static class PerformanceDb
{
    /// <summary>A line of a stored valuation: the instrument, its ledger quantity and its value, none when not Valued.</summary>
    public sealed record Line(Guid InstrumentId, decimal LedgerQuantity, decimal? Value);

    /// <summary>One stored day: its total (as cash) and whether it is complete, with any lines.</summary>
    public sealed record Day(DateOnly Date, decimal Total, bool Complete = true, params Line[] Lines);

    /// <summary>Stores each day by one valuation run and moves <c>ValuedThrough</c> of a Custodial account to the last of
    /// them.</summary>
    public static async Task StoreAsync(Guid accountId, IReadOnlyList<Day> days)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().SingleAsync(row => row.PublicId == accountId);
        var last = days.Max(day => day.Date);
        var run = ValuationRun.Start(account.TenantId, last, ValuationRunTrigger.Scheduled, null, DateTimeOffset.UtcNow);
        run.CreatedBy = "test";
        db.ValuationRuns.Add(run);
        await db.SaveChangesAsync();
        foreach (var day in days)
        {
            var unvalued = day.Complete ? 0 : Math.Max(1, day.Lines.Count(line => line.Value is null));
            var id = await db.Database.SqlQuery<long>($"""
                INSERT INTO [StoredValuations]
                    ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
                     [ValuationRunId], [ValuedAt])
                OUTPUT INSERTED.[Id] AS [Value]
                VALUES ({account.TenantId}, {account.Id}, {day.Date.ToDateTime(TimeOnly.MinValue)}, {account.Currency}, {day.Total}, 0,
                        {day.Total}, {day.Complete}, {unvalued}, {run.Id}, SYSDATETIMEOFFSET())
                """).ToListAsync();
            foreach (var line in day.Lines)
            {
                var instrumentId = await db.Instruments.IgnoreQueryFilters()
                    .Where(row => row.PublicId == line.InstrumentId).Select(row => row.Id).SingleAsync();
                var status = line.Value is null ? (int)ValuationLineStatus.StalePrice : (int)ValuationLineStatus.Valued;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO [StoredValuationLines]
                        ([TenantId], [StoredValuationId], [InstrumentId], [Quantity], [LedgerQuantity], [Status], [Value])
                    VALUES ({account.TenantId}, {id.Single()}, {instrumentId}, {line.LedgerQuantity}, {line.LedgerQuantity}, {status},
                            {line.Value})
                    """);
            }
        }

        // An External account has stored closed days and no ValuedThrough.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Accounts] SET [ValuedThrough] = {last.ToDateTime(TimeOnly.MinValue)} WHERE [PublicId] = {accountId} AND [CustodyMode] = 1");
    }

    /// <summary>Stores every day from <paramref name="first"/> to <paramref name="last"/> with one total, complete.</summary>
    public static Task StoreAsync(Guid accountId, DateOnly first, DateOnly last, decimal total) =>
        StoreAsync(accountId, Enumerable.Range(0, last.DayNumber - first.DayNumber + 1).Select(i => new Day(first.AddDays(i), total)).ToList());

    /// <summary>
    /// An advisory fee collection of <paramref name="amount"/> booked at <paramref name="bookedAt"/>, as the advisory fee
    /// run posts it (advisory-fee-collection R10, R11): a charge of that amount, written as a row, and its <c>Fee</c>
    /// Transaction from the Domain factory.
    /// </summary>
    public static async Task<Guid> PostAdvisoryFeeAsync(Guid accountId, decimal amount, DateTimeOffset bookedAt)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var day = LedgerDay.Of(bookedAt);
        var run = AdvisoryFeeRun.Start(account.TenantId, day, AdvisoryFeeRunTrigger.Scheduled, null, bookedAt);
        run.CreatedBy = "test";
        db.AdvisoryFeeRuns.Add(run);
        await db.SaveChangesAsync();

        var chargeId = Guid.NewGuid();
        var periodTo = new DateOnly(day.Year, day.Month, 1).AddDays(-1);
        var periodFrom = new DateOnly(periodTo.Year, periodTo.Month, 1);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [AdvisoryFeeCharges]
                ([PublicId], [TenantId], [AccountId], [AdvisoryFeeRunId], [Currency], [PeriodFrom], [PeriodTo], [Days], [AverageValue],
                 [AccruedAmount], [Amount], [ChargedAt], [Created], [CreatedBy], [LastModified], [LastModifiedBy])
            VALUES ({chargeId}, {account.TenantId}, {account.Id}, {run.Id}, {account.Currency}, {periodFrom.ToDateTime(TimeOnly.MinValue)},
                    {periodTo.ToDateTime(TimeOnly.MinValue)}, {periodTo.Day}, 100000, {amount}, {amount}, {bookedAt}, {bookedAt}, 'test', {bookedAt}, 'test')
            """);
        var charge = await db.AdvisoryFeeCharges.IgnoreQueryFilters().SingleAsync(row => row.PublicId == chargeId);

        var posting = Transaction.PostAdvisoryFee(
            account.TenantId, account.Id, account.Currency, 2, charge, amount, bookedAt, TransactionSource.AdvisoryFeeRun(run.PublicId));
        charge.Collect(amount);
        posting.CreatedBy = "test";
        posting.CashLegs.ForEach(leg => leg.CreatedBy = "test");
        db.Transactions.Add(posting);
        await db.SaveChangesAsync();
        return posting.PublicId;
    }

    /// <summary>The flows of a period as <see cref="IAccountFlows"/> reads them, for the account as it is stored.</summary>
    public static async Task<IReadOnlyList<ReturnFlow>> FlowsAsync(Guid accountId, DateOnly from, DateOnly to, bool fromFirstDay = false)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        return await scope.ServiceProvider.GetRequiredService<IAccountFlows>().ReadAsync(account, from, to, fromFirstDay, CancellationToken.None);
    }

    /// <summary>A UTC instant of a day.</summary>
    public static DateTimeOffset At(DateOnly day, int hour, int minute = 0) =>
        new(day.ToDateTime(new TimeOnly(hour, minute)), TimeSpan.Zero);

    /// <summary>The <c>bookedAt</c> of a body: a UTC instant as text.</summary>
    public static string Iso(DateOnly day, int hour, int minute = 0) => At(day, hour, minute).ToString("yyyy-MM-ddTHH:mm:ssZ");
}
