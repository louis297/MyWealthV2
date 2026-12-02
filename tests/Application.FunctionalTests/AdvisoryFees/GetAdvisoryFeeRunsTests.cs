using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R1, R28: <c>GET /fees/advisory-runs</c> and one run.</summary>
[Parallelizable]
public class GetAdvisoryFeeRunsTests : TestBase
{
    private static readonly DateOnly Older = new(2026, 3, 4);
    private static readonly DateOnly Newer = new(2026, 3, 11);

    [Test]
    public async Task List_IsNewestFirst_FiltersByTriggerAndThroughDate_AndASystemAdminNamesTheTenant()
    {
        var world = await NominatedWorld.CreateAsync();
        var older = (await RunAsync(world.Tenant.Id, Older)).PublicId;
        var newer = (await RunAsync(world.Tenant.Id, Newer, AdvisoryFeeRunTrigger.Manual, world.Adviser.Id)).PublicId;
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var admin = world.TenantAdmin.AccessToken;

        var list = await GetAsync(admin, Runs);
        Ids(list).ShouldBe([newer, older]);
        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32())
            .ShouldBe((1, 20, 2));
        Ids(await GetAsync(admin, $"{Runs}?trigger=Manual")).ShouldBe([newer]);
        Ids(await GetAsync(admin, $"{Runs}?trigger=Scheduled,Manual")).ShouldBe([newer, older]);
        Ids(await GetAsync(admin, $"{Runs}?from=2026-03-05")).ShouldBe([newer]);
        Ids(await GetAsync(admin, $"{Runs}?to=2026-03-04")).ShouldBe([older]);
        Ids(await GetAsync(admin, $"{Runs}?pageSize=1&page=2")).ShouldBe([older]);
        Ids(await GetAsync(system, $"{Runs}?tenantId={world.Tenant.PublicId}")).ShouldBe([newer, older]);

        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Runs}?trigger=Daily", admin))).Keys.ShouldContain("Trigger");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Runs}?trigger=0", admin))).Keys.ShouldContain("Trigger");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Runs}?from=4-3-2026", admin))).Keys.ShouldContain("From");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Runs}?to=soon", admin))).Keys.ShouldContain("To");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Runs}?from=2026-03-11&to=2026-03-04", admin)))
            .Keys.ShouldContain("From");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, Runs, system))).Keys.ShouldContain("TenantId");
        (await Send(HttpMethod.Get, $"{Runs}?tenantId={Guid.NewGuid()}", system)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"{Runs}?tenantId={world.Tenant.PublicId}", admin)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>§8.1: the run of Friday 22 January, for a Tenant with that one account, and its totals.</summary>
    [Test]
    public async Task Item_HasTheFieldsOfR28_AndTheTotalsOfTheRowsItStored()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await SetValuedThroughAsync(world.AccountId, Day(1, 18));
        var scheduled = (await RunAsync(world.TenantId, Day(1, 18))).PublicId;
        await SetValuedThroughAsync(world.AccountId, Day(1, 20));
        var manual = (await RunAsync(world.TenantId, Day(1, 20), AdvisoryFeeRunTrigger.Manual, world.Nominated.Adviser.Id)).PublicId;
        var admin = world.Nominated.TenantAdmin.AccessToken;

        var item = await GetAsync(admin, $"{Runs}/{manual}");
        item.EnumerateObject().Select(property => property.Name).ShouldBe([
            "id", "throughDate", "billingDate", "trigger", "ranBy", "accountId", "startedAt", "completedAt", "accountsProcessed",
            "accountsFailed", "daysAccrued", "daysIncomplete", "chargesCreated", "collectionsPosted", "totals"
        ]);
        item.GetProperty("ranBy").GetProperty("id").GetGuid().ShouldBe(world.Nominated.Adviser.PublicId);
        item.GetProperty("ranBy").GetProperty("name").GetString().ShouldBe(world.Nominated.Adviser.Name);
        item.GetProperty("throughDate").GetString().ShouldBe(Day(1, 20).ToString("yyyy-MM-dd"));
        (item.GetProperty("accountsProcessed").GetInt32(), item.GetProperty("daysAccrued").GetInt32()).ShouldBe((1, 2));
        var totals = item.GetProperty("totals").EnumerateArray().ToList();
        totals.Count.ShouldBe(1);
        totals[0].GetProperty("currency").GetString().ShouldBe("NZD");
        totals[0].GetProperty("daysAccrued").GetInt32().ShouldBe(2);
        totals[0].GetProperty("amount").GetDecimal().ShouldBe(31.50684932m);

        var first = await GetAsync(admin, $"{Runs}/{scheduled}");
        first.GetProperty("ranBy").ValueKind.ShouldBe(JsonValueKind.Null);
        first.GetProperty("trigger").GetString().ShouldBe("Scheduled");
        first.GetProperty("totals")[0].GetProperty("amount").GetDecimal().ShouldBe(15.75342466m);

        var listed = (await GetAsync(admin, Runs)).GetProperty("items").EnumerateArray().First();
        listed.EnumerateObject().Select(property => property.Name).ShouldBe(item.EnumerateObject().Select(property => property.Name));
        listed.GetProperty("totals")[0].GetProperty("amount").GetDecimal().ShouldBe(31.50684932m);
    }

    [Test]
    public async Task ARunThatStoredNothing_HasNoTotals()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = (await RunAsync(world.Tenant.Id, Older)).PublicId;

        (await GetAsync(world.TenantAdmin.AccessToken, $"{Runs}/{id}")).GetProperty("totals").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsRunIs404_AndTheListShowsOnlyOurs()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var ours = (await RunAsync(world.Tenant.Id, Older)).PublicId;
        var theirs = (await RunAsync(south.Tenant.Id, Older)).PublicId;
        var admin = world.TenantAdmin.AccessToken;

        (await Send(HttpMethod.Get, $"{Runs}/{theirs}", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"{Runs}/{Guid.NewGuid()}", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, $"{Runs}/12", admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        Ids(await GetAsync(admin, Runs)).ShouldBe([ours]);
        Ids(await GetAsync(south.TenantAdmin.AccessToken, Runs)).ShouldBe([theirs]);
    }
}
