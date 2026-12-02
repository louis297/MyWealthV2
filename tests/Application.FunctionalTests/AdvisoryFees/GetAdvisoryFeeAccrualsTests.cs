using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R1, R25, R26, R29, R30: the two account fields and
/// <c>GET /accounts/{accountId}/advisory-fee-accruals</c>, on the worked example of §1.1.</summary>
[Parallelizable]
public class GetAdvisoryFeeAccrualsTests : TestBase
{
    private static string Accruals(Guid accountId) => $"/accounts/{accountId}/advisory-fee-accruals";

    private static async Task<AdvisoryFeeWorld> AccruedAsync(DateOnly through)
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        await SetValuedThroughAsync(world.AccountId, through);
        await RunAsync(world.TenantId, through);
        return world;
    }

    /// <summary>§8.1: the rows of 9 to 12 February, newest first, and every field.</summary>
    [Test]
    public async Task TheRowsOfADayRange_NewestFirst_WithEveryField()
    {
        var world = await AccruedAsync(Day(2, 19));
        var token = world.Nominated.TenantAdmin.AccessToken;

        var page = await GetAsync(token, $"{Accruals(world.AccountId)}?from={Day(2, 9):yyyy-MM-dd}&to={Day(2, 12):yyyy-MM-dd}");

        (page.GetProperty("page").GetInt32(), page.GetProperty("pageSize").GetInt32(), page.GetProperty("totalCount").GetInt32())
            .ShouldBe((1, 20, 4));
        var items = page.GetProperty("items").EnumerateArray().ToList();
        items[0].EnumerateObject().Select(property => property.Name)
            .ShouldBe(["date", "value", "complete", "ratePercent", "scheduleId", "amount", "chargeId", "billable"]);
        items.Select(item => item.GetProperty("date").GetString())
            .ShouldBe(new[] { Day(2, 12), Day(2, 11), Day(2, 10), Day(2, 9) }.Select(day => (string?)day.ToString("yyyy-MM-dd")));
        items.Select(item => (item.GetProperty("value").GetDecimal(), item.GetProperty("complete").GetBoolean(),
                item.GetProperty("ratePercent").GetDecimal(), item.GetProperty("amount").GetDecimal()))
            .ShouldBe(new List<(decimal, bool, decimal, decimal)>
            {
                (1068800m, true, 0.7807m, 22.86027397m), (648800m, false, 0.8541m, 15.18246575m),
                (648800m, false, 0.8541m, 15.18246575m), (1062400m, true, 0.7824m, 22.77260274m)
            });
        items.ShouldAllBe(item => item.GetProperty("scheduleId").GetGuid() == world.S2Id);
    }

    [Test]
    public async Task TheCompleteFilter_AndPaging()
    {
        var world = await AccruedAsync(Day(2, 19));
        var token = world.Nominated.TenantAdmin.AccessToken;

        (await GetAsync(token, $"{Accruals(world.AccountId)}?complete=false")).GetProperty("totalCount").GetInt32().ShouldBe(2);
        (await GetAsync(token, $"{Accruals(world.AccountId)}?complete=true")).GetProperty("totalCount").GetInt32().ShouldBe(31);
        var page = await GetAsync(token, $"{Accruals(world.AccountId)}?pageSize=100");
        page.GetProperty("totalCount").GetInt32().ShouldBe(33);
        page.GetProperty("items").EnumerateArray().Sum(item => item.GetProperty("amount").GetDecimal()).ShouldBe(629.32931506m);
        var second = await GetAsync(token, $"{Accruals(world.AccountId)}?pageSize=20&page=2");
        second.GetProperty("items").GetArrayLength().ShouldBe(13);
        second.GetProperty("items")[12].GetProperty("date").GetString().ShouldBe(Day(1, 18).ToString("yyyy-MM-dd"));
    }

    [Test]
    public async Task BadDates_Return400()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;

        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Accruals(world.AccountId)}?from=1-2-2026", token)))
            .Keys.ShouldContain("From");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Accruals(world.AccountId)}?to=soon", token)))
            .Keys.ShouldContain("To");
        (await CustodialHttp.ErrorsAsync(await Send(HttpMethod.Get, $"{Accruals(world.AccountId)}?from=2026-02-11&to=2026-02-10", token)))
            .Keys.ShouldContain("From");
        (await Send(HttpMethod.Get, $"{Accruals(world.AccountId)}?pageSize=101", token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>R25, §8.1: after the run of Tuesday 2 February and of Sunday 21 February.</summary>
    [Test]
    public async Task TheAccountItem_HasTheAccruedAmount_AndTheAccruedThroughDate()
    {
        var world = await AccruedAsync(Day(1, 31));
        var token = world.Nominated.TenantAdmin.AccessToken;

        // Advisory-fee-collection R26: only the rows no charge has billed count; the days of this world are moved back
        // 364 days, so a calendar month of them is billed once it is accrued in full.
        var item = await AccountClosureHttp.AccountAsync(token, world.AccountId);
        var notBilled = (await RowsAsync(world.AccountId)).Where(row => row.AdvisoryFeeChargeId == null).Sum(row => row.Amount);
        notBilled.ShouldBeLessThan(221.49315070m);
        item.GetProperty("accruedAdvisoryFee").GetDecimal().ShouldBe(notBilled);
        item.GetProperty("advisoryFeeAccruedThrough").GetString().ShouldBe(Day(1, 31).ToString("yyyy-MM-dd"));

        await SetValuedThroughAsync(world.AccountId, Day(2, 19));
        await RunAsync(world.TenantId, Day(2, 19));
        var listed = (await GetAsync(token, "/accounts?pageSize=100")).GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == world.AccountId);
        listed.GetProperty("accruedAdvisoryFee").GetDecimal()
            .ShouldBe((await RowsAsync(world.AccountId)).Where(row => row.AdvisoryFeeChargeId == null).Sum(row => row.Amount));
        listed.GetProperty("advisoryFeeAccruedThrough").GetString().ShouldBe(Day(2, 19).ToString("yyyy-MM-dd"));
    }

    [Test]
    public async Task AnExternalAccount_AndAnAccountNeverAccrued_AnswerAnEmptyPage_Zero_AndNull()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var token = world.Nominated.TenantAdmin.AccessToken;
        var external = await CustodialHttp.OpenExternalAsync(token, world.Nominated.Customer.PublicId, currency: "NZD");

        foreach (var account in new[] { external, world.AccountId })
        {
            (await GetAsync(token, Accruals(account))).GetProperty("totalCount").GetInt32().ShouldBe(0);
            var item = await AccountClosureHttp.AccountAsync(token, account);
            item.GetProperty("accruedAdvisoryFee").GetDecimal().ShouldBe(0m);
            item.GetProperty("advisoryFeeAccruedThrough").ValueKind.ShouldBe(JsonValueKind.Null);
        }
    }

    /// <summary>R1, R30: the Customer reads their own and sees every field; an Adviser reads an assigned Customer's.</summary>
    [Test]
    public async Task TheCustomerAndTheAssignedAdviser_ReadTheRows_AndEveryField()
    {
        var world = await AccruedAsync(Day(1, 20));

        foreach (var token in new[] { world.Nominated.CustomerToken.AccessToken, world.Nominated.AdviserToken.AccessToken })
        {
            var items = (await GetAsync(token, Accruals(world.AccountId))).GetProperty("items").EnumerateArray().ToList();
            items.Count.ShouldBe(3);
            items[0].GetProperty("scheduleId").GetGuid().ShouldBe(world.S1Id);
            (await AccountClosureHttp.AccountAsync(token, world.AccountId)).GetProperty("accruedAdvisoryFee").GetDecimal()
                .ShouldBe(47.26027398m);
        }
    }

    /// <summary>R1: an Adviser and a Customer who may not read the Account, another Tenant and a missing id → 404.</summary>
    /// <summary>Advisory-fee-at-closure R13, R16: a row that waits is billable; a billed row and a row before an
    /// earlier completed closure are not; the billable rows sum to accruedAdvisoryFee.</summary>
    [Test]
    public async Task Billable_IsTrueOnlyOnARowThatMayStillBeBilled()
    {
        var world = await ClosureFeeWorld.CreateAsync(funding: 50_000m);
        var account = world.AccountId;
        await StoreAsync(account, CollectionWorld.On(4, 1), CollectionWorld.On(4, 12), 50_000m);
        await SetValuedThroughAsync(account, CollectionWorld.On(4, 10));
        await AccrueAsync(account, CollectionWorld.On(4, 10));
        await ClosureFeeWorld.InsertCompletedClosureAsync(account, CollectionWorld.On(4, 12));
        await StoreAsync(account, CollectionWorld.On(4, 13), CollectionWorld.On(5, 2), 0m);
        await StoreAsync(account, CollectionWorld.On(5, 3), CollectionWorld.On(6, 5), 50_000m);
        await SetValuedThroughAsync(account, CollectionWorld.On(6, 5));
        await AccrueAsync(account, CollectionWorld.On(6, 5));

        var items = (await GetAsync(world.TenantAdmin, $"{Accruals(account)}?pageSize=100")).GetProperty("items").EnumerateArray()
            .Select(item => (
                Date: DateOnly.Parse(item.GetProperty("date").GetString()!),
                Billed: item.GetProperty("chargeId").ValueKind != JsonValueKind.Null,
                Billable: item.GetProperty("billable").GetBoolean(),
                Amount: item.GetProperty("amount").GetDecimal()))
            .ToList();

        items.Count.ShouldBe(44);
        items.Where(item => item.Date <= CollectionWorld.On(4, 10)).ShouldAllBe(item => !item.Billed && !item.Billable);
        items.Where(item => item.Date.Month == 5).ShouldAllBe(item => item.Billed && !item.Billable);
        items.Where(item => item.Date.Month == 6).ShouldAllBe(item => !item.Billed && item.Billable);
        var accountItem = await AccountClosureHttp.AccountAsync(world.TenantAdmin, account);
        accountItem.GetProperty("accruedAdvisoryFee").GetDecimal()
            .ShouldBe(items.Where(item => item.Billable).Sum(item => item.Amount));
    }

    [Test]
    public async Task AnAccountTheCallerMayNotRead_Returns404()
    {
        var world = await AccruedAsync(Day(1, 20));
        var south = await AdvisoryFeeWorld.CreateAsync("South Advisory", "south-advisory");
        var olga = await InterestHttp.OpenCustodialAsync(
            world.TenantId, world.Nominated.TenantAdmin.AccessToken, world.Nominated.OtherCustomer.PublicId, "NZD");

        (await Send(HttpMethod.Get, Accruals(world.AccountId), world.Nominated.OtherCustomerToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Accruals(olga), world.Nominated.AdviserToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Accruals(world.AccountId), south.Nominated.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Accruals(Guid.NewGuid()), world.Nominated.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Accruals(world.AccountId), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
