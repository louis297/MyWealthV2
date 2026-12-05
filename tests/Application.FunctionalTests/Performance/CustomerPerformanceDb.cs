using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Application.Performance;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;

namespace MyWealthV2.Application.FunctionalTests.Performance;

/// <summary>Rows and reads of the Customer performance tests (customer-performance §10).</summary>
internal static class CustomerPerformanceDb
{
    public static DateOnly Jun(int day) => new(2026, 6, day);

    public static DateOnly Jul(int day) => new(2026, 7, day);

    /// <summary>The performance of the Customer as <see cref="ICustomerPerformance"/> reads it.</summary>
    public static async Task<CustomerPerformanceRead> ReadAsync(Guid customerId, DateOnly? from = null, DateOnly? to = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var customer = await db.DomainUsers.IgnoreQueryFilters().AsNoTracking().SingleAsync(user => user.PublicId == customerId);
        return await scope.ServiceProvider.GetRequiredService<ICustomerPerformance>()
            .ForPeriodAsync(customer, from, to, CancellationToken.None);
    }

    /// <summary>An account of the Customer, made Custodial and opened at 01:00 UTC of <paramref name="created"/>.</summary>
    public static async Task<Guid> OpenCustodialAsync(string token, Guid customerId, string currency, DateOnly created, string name = "Managed")
    {
        var accountId = await AccountHttp.OpenAccountAsync(token, customerId, name, "Brokerage", currency);
        await ValuationRunDb.MakeCustodialAsync(accountId, At(created, 1));
        return accountId;
    }

    /// <summary>Closes the account by a closure completed at 10:00 UTC of <paramref name="day"/>, written as rows.</summary>
    public static async Task CloseAsync(Guid accountId, DateOnly day, int requestedByUserId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var account = await db.Accounts.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.PublicId == accountId);
        var at = At(day, 10);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency],
                 [CashBalanceAtRequest], [PayoutAmount], [CompletedAt], [Created], [CreatedBy])
            VALUES ({Guid.NewGuid()}, {account.TenantId}, {account.Id}, 1, 'Closed for a test', {requestedByUserId}, {at}, {account.Currency},
                    0, 0, {at}, {at}, 'test');
            UPDATE [Accounts] SET [Status] = 1 WHERE [Id] = {account.Id};
            """);
    }

    /// <summary>Stores every day from <paramref name="first"/> to <paramref name="last"/> with one total.</summary>
    public static Task StoreDaysAsync(Guid accountId, DateOnly first, DateOnly last, decimal total, bool complete = true) =>
        StoreAsync(accountId, Enumerable.Range(0, last.DayNumber - first.DayNumber + 1)
            .Select(i => new Day(first.AddDays(i), total, complete)).ToList());

    public static async Task SetReportingCurrencyAsync(int tenantId, string currency)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Tenants] SET [ReportingCurrency] = {currency} WHERE [Id] = {tenantId}");
    }
}
