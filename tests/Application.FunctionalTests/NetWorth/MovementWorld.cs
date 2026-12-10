using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Performance;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.NetWorth;

/// <summary>
/// The worked example of funds-under-management-report §1.1: Customer A of customer-performance §1.1 with Adviser Ann,
/// unchanged, and an External account of hers with entries and stored days that are in no figure; and Customer B with
/// Adviser Ben, with one Custodial account M1 in NZD created on Monday 1 June 2026, W1 a payment of 2,000.00 on
/// Wednesday 24 June and F1 an advisory fee of 10.40 on Thursday 2 July. M1 is stored every day from 1 June to 5 July:
/// 25,000.00 through 23 June, 23,000.00 from 24 to 28 June, 23,180.00 from 29 June to 4 July and 23,410.00 on 5 July.
/// </summary>
internal sealed record MovementWorld(CustomerPerformanceWorld A, User Ben, User CustomerB, Guid M1, Guid External, Guid W1, Guid F1)
{
    public Tenant Tenant => A.Tenant;

    public string Token => A.Token;

    public static async Task<MovementWorld> CreateAsync()
    {
        var a = await CustomerPerformanceWorld.CreateAsync();
        var ben = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ben Adviser", "ben@north.example", "Password1!", a.Tenant.Id);
        var customerB = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Bea Customer", "bea@north.example", "Password1!", a.Tenant.Id, ben.Id);

        var m1 = await OpenAsync(a.Token, customerB.PublicId, "NZD", "M1");
        await PostAsync(a.Token, Cash(m1, "TransferIn", 25_000.00m, Iso(Jun(1), 10)));
        var w1 = await PostAsync(a.Token, Cash(m1, "TransferOut", -2_000.00m, Iso(Jun(24), 10)));
        await MakeCustodialAsync(m1, Jun(1));
        var f1 = await PostAdvisoryFeeAsync(m1, 10.40m, At(Jul(2), 3, 10));
        await StoreAsync(m1, Enumerable.Range(0, 35)
            .Select(i => Jun(1).AddDays(i))
            .Select(day => new Day(day, day < Jun(24) ? 25_000.00m : day < Jun(29) ? 23_000.00m : day < Jul(5) ? 23_180.00m : 23_410.00m))
            .ToList());

        var external = await OpenAsync(a.Token, a.Customer.PublicId, "NZD", "Held elsewhere");
        await PostAsync(a.Token, Cash(external, "TransferIn", 9_999.00m, Iso(Jun(20), 10)));
        await PostAsync(a.Token, Cash(external, "TransferOut", -999.00m, Iso(Jun(30), 10)));
        await StoreAsync(external, [new Day(Jun(14), 0.00m), new Day(Jul(5), 9_000.00m)]);

        return new MovementWorld(a, ben, customerB, m1, external, w1, f1);
    }

    /// <summary>The movement of the firm, or of the Customers of one Adviser, as <see cref="IFundsUnderManagementMovement"/>
    /// reads it, with the entries per Adviser for the firm.</summary>
    public static async Task<FundsUnderManagementMovementRead> ReadAsync(
        int tenantId, DateOnly from, DateOnly to, int? adviserId = null, int? customerId = null)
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
                  && (customerId == null || account.CustomerId == customerId)
            select account;
        return await scope.ServiceProvider.GetRequiredService<IFundsUnderManagementMovement>()
            .ForPeriodAsync(tenant, accounts, from, to, adviserId is null && customerId is null, CancellationToken.None);
    }
}
