using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.Reports;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Reports.Batches.BatchHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.Batches;

/// <summary>Report-batches R7: the Customers of a batch, worked out from the choices, the Custodial accounts and their
/// closures, for the fourth quarter of 2026.</summary>
[Parallelizable]
public class BatchCustomersTests : TestBase
{
    private static readonly DateOnly From = new(2026, 10, 1);

    private static readonly DateOnly To = new(2026, 12, 31);

    private static DateOnly Day(int year, int month, int day) => new(year, month, day);

    private sealed record Firm(int TenantId, Guid TenantPublicId, string Token, User Adviser)
    {
        public async Task<User> CustomerAsync(string name) =>
            await TestApp.CreatePersonAsync(
                UserRole.Customer, name, $"{name.ToLowerInvariant().Replace(' ', '.')}@{TenantPublicId:N}.example", "Password1!", TenantId, Adviser.Id);
    }

    private static async Task<Firm> FirmAsync(string name = "North Advisory", string code = "north-advisory", string domain = "north.example")
    {
        var (tenant, adviser, _, tokens) = await AccountHttp.SignInTenantAdmin(
            name, code, $"tess@{domain}", adviserEmail: $"ann@{domain}", customerEmail: $"ned@{domain}");
        await GrantAsync(tenant.PublicId, StatementId);
        return new Firm(tenant.Id, tenant.PublicId, tokens.AccessToken, adviser);
    }

    private static async Task<IReadOnlyList<Guid>> CustomersAsync(int tenantId, Guid reportId, DateOnly? from = null, DateOnly? to = null)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = await db.Reports.AsNoTracking().SingleAsync(row => row.PublicId == reportId);
        var customers = await scope.ServiceProvider.GetRequiredService<BatchCustomers>()
            .ForAsync(tenantId, report.Id, from ?? From, to ?? To, CancellationToken.None);
        return customers.Select(customer => customer.PublicId).ToList();
    }

    /// <summary>A Customer with one Custodial account opened on <paramref name="opened"/>, closed on <paramref name="closed"/>
    /// if given, and the statement turned on unless <paramref name="on"/> is false.</summary>
    private static async Task<User> CustomerAsync(Firm firm, string name, DateOnly opened, DateOnly? closed = null, bool on = true)
    {
        var customer = await firm.CustomerAsync(name);
        var account = await OpenCustodialAsync(firm.Token, customer.PublicId, "NZD", opened);
        if (closed is { } day)
        {
            await CloseAsync(account, day, firm.Adviser.Id);
        }

        if (on)
        {
            await TurnAsync(firm.Token, customer.PublicId, StatementId, enabled: true);
        }

        return customer;
    }

    // §1.1: A, B, C and D are in; E, F, G and H are not.
    [Test]
    public async Task TheEightCustomersOfTheWorkedExample()
    {
        var firm = await FirmAsync();
        var a = await CustomerAsync(firm, "A Customer", Day(2026, 1, 10));
        var b = await CustomerAsync(firm, "B Customer", Day(2026, 11, 20));
        var c = await CustomerAsync(firm, "C Customer", Day(2026, 1, 10), closed: Day(2026, 10, 15));
        var d = await CustomerAsync(firm, "D Customer", Day(2026, 1, 10));
        var e = await firm.CustomerAsync("E Customer");
        await OpenAsync(firm.Token, e.PublicId, "NZD", "Old broker");
        await TurnAsync(firm.Token, e.PublicId, StatementId, enabled: true);
        await CustomerAsync(firm, "F Customer", Day(2026, 1, 10), closed: Day(2026, 8, 30));
        await CustomerAsync(firm, "G Customer", Day(2027, 1, 2));
        await CustomerAsync(firm, "H Customer", Day(2026, 1, 10), on: false);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([a.PublicId, b.PublicId, c.PublicId, d.PublicId]);
    }

    [Test]
    public async Task WithNoChoiceStored_NobodyIsIn()
    {
        var firm = await FirmAsync();
        await CustomerAsync(firm, "A Customer", Day(2026, 1, 10), on: false);
        await CustomerAsync(firm, "B Customer", Day(2026, 11, 20), on: false);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBeEmpty();
    }

    [Test]
    public async Task ACustomerTurnedOnAndOffAgain_IsNotIn()
    {
        var firm = await FirmAsync();
        var a = await CustomerAsync(firm, "A Customer", Day(2026, 1, 10));
        await TurnAsync(firm.Token, a.PublicId, StatementId, enabled: false);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBeEmpty();
    }

    [Test]
    public async Task TheChoiceOfAnotherReport_DoesNotCount()
    {
        var firm = await FirmAsync();
        var a = await CustomerAsync(firm, "A Customer", Day(2026, 1, 10), on: false);
        await StoreChoiceAsync(firm.TenantId, a.PublicId, PerformanceId, enabled: true);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBeEmpty();
        (await CustomersAsync(firm.TenantId, PerformanceId)).ShouldBe([a.PublicId]);
    }

    [Test]
    public async Task ADisabledCustomer_IsIn()
    {
        var firm = await FirmAsync();
        var a = await CustomerAsync(firm, "A Customer", Day(2026, 1, 10));
        await DisableAsync(a.PublicId);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([a.PublicId]);
    }

    // An account expected on from or on to is in; one expected only the day before from or the day after to is not.
    [Test]
    public async Task TheFirstAndTheLastDayOfThePeriod_Count()
    {
        var firm = await FirmAsync();
        var closedOnFrom = await CustomerAsync(firm, "Closed On From", Day(2026, 1, 10), closed: From);
        await CustomerAsync(firm, "Closed Before From", Day(2026, 1, 10), closed: From.AddDays(-1));
        var openedOnTo = await CustomerAsync(firm, "Opened On To", To);
        await CustomerAsync(firm, "Opened After To", To.AddDays(1));

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([closedOnFrom.PublicId, openedOnTo.PublicId]);
    }

    // The custody mode of each account is the one it has when the batch starts.
    [Test]
    public async Task AnAccountMadeCustodialAfterThePeriod_Counts_AsItIsCustodialAtTheStart()
    {
        var firm = await FirmAsync();
        var customer = await firm.CustomerAsync("A Customer");
        var account = await OpenAsync(firm.Token, customer.PublicId, "NZD");
        await SetCreatedAsync(account, Day(2026, 5, 1));
        await TurnAsync(firm.Token, customer.PublicId, StatementId, enabled: true);
        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBeEmpty();

        // Made Custodial now; the account keeps the day it was opened.
        await MakeCustodialAsync(account, Day(2026, 5, 1));

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([customer.PublicId]);
    }

    // A Closed account whose closure has not completed has no last day (valuation-history R6).
    [Test]
    public async Task AClosedAccountWithNoCompletedClosure_IsExpected()
    {
        var firm = await FirmAsync();
        var customer = await CustomerAsync(firm, "A Customer", Day(2026, 1, 10));
        await MarkAllClosedAsync(customer.PublicId);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([customer.PublicId]);
    }

    // The latest completed closure of an account counts.
    [Test]
    public async Task TheLatestCompletedClosure_Counts()
    {
        var firm = await FirmAsync();
        var customer = await firm.CustomerAsync("A Customer");
        var account = await OpenCustodialAsync(firm.Token, customer.PublicId, "NZD", Day(2026, 1, 10));
        await CloseAsync(account, Day(2026, 8, 30), firm.Adviser.Id);
        await CloseAsync(account, Day(2026, 11, 2), firm.Adviser.Id);
        await TurnAsync(firm.Token, customer.PublicId, StatementId, enabled: true);

        (await CustomersAsync(firm.TenantId, StatementId)).ShouldBe([customer.PublicId]);
    }

    [Test]
    public async Task TwoTenants_TheCustomersOfAnotherTenantAreNeverIn()
    {
        var north = await FirmAsync();
        var south = await FirmAsync("South Advisory", "south-advisory", "south.example");
        var a = await CustomerAsync(north, "A Customer", Day(2026, 1, 10));
        var s = await CustomerAsync(south, "S Customer", Day(2026, 1, 10));

        (await CustomersAsync(north.TenantId, StatementId)).ShouldBe([a.PublicId]);
        (await CustomersAsync(south.TenantId, StatementId)).ShouldBe([s.PublicId]);
    }

    private static async Task StoreChoiceAsync(int tenantId, Guid customerId, Guid reportId, bool enabled)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [CustomerAutomaticReports] ([TenantId], [CustomerId], [ReportId], [Enabled], [Created], [CreatedBy])
            SELECT {tenantId}, u.[Id], r.[Id], {enabled}, SYSDATETIMEOFFSET(), N'test'
            FROM [Users] u CROSS JOIN [Reports] r WHERE u.[PublicId] = {customerId} AND r.[PublicId] = {reportId};
            """);
    }

    private static async Task SetCreatedAsync(Guid accountId, DateOnly day)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(1, 0)), TimeSpan.Zero);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Accounts] SET [Created] = {at} WHERE [PublicId] = {accountId}");
    }

    private static async Task MarkAllClosedAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE a SET [Status] = 1 FROM [Accounts] a JOIN [Users] u ON u.[Id] = a.[CustomerId] WHERE u.[PublicId] = {customerId};
            """);
    }
}
