using MyWealthV2.Application.FunctionalTests.Interest;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Valuations;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>
/// The world of advisory-fee-accrual §1.1: one Custodial account in NZD opened on Monday 11 January, the schedules S1
/// (from Monday 18 January) and S2 (from Monday 8 February), and the stored valuation of each of the forty days. Days
/// are moved back 364 days (<see cref="AdvisoryFeeDb.Day"/>). <c>ValuedThrough</c> is not set: a test moves it as the
/// valuation run would.
/// </summary>
internal sealed class AdvisoryFeeWorld
{
    private AdvisoryFeeWorld(NominatedWorld nominated, int tenantId, Guid accountId, Guid s1, Guid s2)
    {
        Nominated = nominated;
        TenantId = tenantId;
        AccountId = accountId;
        S1Id = s1;
        S2Id = s2;
    }

    public NominatedWorld Nominated { get; }

    public int TenantId { get; }

    public Guid AccountId { get; }

    public Guid S1Id { get; }

    public Guid S2Id { get; }

    public static async Task<AdvisoryFeeWorld> CreateAsync(string name = "North Advisory", string code = "north-advisory")
    {
        var nominated = await NominatedWorld.CreateAsync(name, code);
        var tenantId = nominated.Tenant.Id;
        var accountId = await InterestHttp.OpenCustodialAsync(
            tenantId, nominated.AdviserToken.AccessToken, nominated.Customer.PublicId, "NZD");
        await ValuationRunDb.SetCreatedAsync(accountId, Day(1, 11));
        var s1 = await InsertScheduleAsync(tenantId, "NZD", Day(1, 18), S1);
        var s2 = await InsertScheduleAsync(tenantId, "NZD", Day(2, 8), S2);

        await StoreAsync(accountId, Day(1, 11), Day(1, 24), 600_000.00m);
        await StoreAsync(accountId, Day(1, 25), Day(1, 27), 598_800.00m);
        await StoreAsync(accountId, Day(1, 28), Day(2, 3), 612_400.00m);
        await StoreAsync(accountId, Day(2, 4), Day(2, 9), 1_062_400.00m);
        await StoreAsync(accountId, Day(2, 10), Day(2, 11), 648_800.00m, complete: false);
        await StoreAsync(accountId, Day(2, 12), Day(2, 19), 1_068_800.00m);
        return new AdvisoryFeeWorld(nominated, tenantId, accountId, s1, s2);
    }
}
