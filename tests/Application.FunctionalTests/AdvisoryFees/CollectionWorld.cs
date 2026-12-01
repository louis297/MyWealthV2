using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>
/// The world of advisory-fee-collection §1.1: one Tenant with the NZD schedule 1.00 % from 0 and 0.75 % from 500,000 in
/// effect from Thursday 1 April. The days of §1.1 are in 2027; they are moved back six years to 2021
/// (<see cref="On"/>), 313 weeks, so each keeps its weekday, every month keeps its length, and every day is long final.
/// Accounts are opened on 25 March. Stored valuations are written as rows and <c>ValuedThrough</c> is moved by the test.
/// </summary>
internal sealed class CollectionWorld
{
    private CollectionWorld(NominatedWorld nominated, int tenantId, Guid scheduleId)
    {
        Nominated = nominated;
        TenantId = tenantId;
        ScheduleId = scheduleId;
    }

    public NominatedWorld Nominated { get; }

    public int TenantId { get; }

    public Guid ScheduleId { get; }

    /// <summary>A day of §1.1 moved to 2021: Thursday 1 April 2027 is Thursday 1 April 2021.</summary>
    public static DateOnly On(int month, int day) => new(2021, month, day);

    public static async Task<CollectionWorld> CreateAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var nominated = await NominatedWorld.CreateAsync(name, code);
        var tenantId = nominated.Tenant.Id;
        var schedule = await InsertScheduleAsync(tenantId, "NZD", On(4, 1), S1);
        return new CollectionWorld(nominated, tenantId, schedule);
    }

    /// <summary>A Custodial account of the world's Customer, opened on 25 March.</summary>
    public async Task<Guid> OpenAsync(string currency = "NZD")
    {
        var account = await InterestHttp.OpenCustodialAsync(
            TenantId, Nominated.AdviserToken.AccessToken, Nominated.Customer.PublicId, currency);
        await ValuationRunDb.SetCreatedAsync(account, On(3, 25));
        return account;
    }

    /// <summary>Stores the days from <paramref name="first"/> to <paramref name="last"/> with <paramref name="total"/>
    /// and moves <c>ValuedThrough</c> to <paramref name="last"/>, as the valuation run would.</summary>
    public static async Task ValueAsync(Guid accountId, DateOnly first, DateOnly last, decimal total)
    {
        await StoreAsync(accountId, first, last, total);
        await SetValuedThroughAsync(accountId, last);
    }

    /// <summary>The charges of the account, the earliest first.</summary>
    public static async Task<List<AdvisoryFeeCharge>> ChargesAsync(Guid accountId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = await db.Accounts.IgnoreQueryFilters().Where(row => row.PublicId == accountId).Select(row => row.Id).SingleAsync();
        return await db.AdvisoryFeeCharges.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.AccountId == id).OrderBy(row => row.PeriodTo).ThenBy(row => row.Id).ToListAsync();
    }
}
