using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountClosures;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Interest;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeHttp;

namespace MyWealthV2.Application.FunctionalTests.AdvisoryFees;

/// <summary>Advisory-fee-accrual R1, R27, R30: <c>GET /accounts/{accountId}/advisory-fee-schedule</c>, the rates of an
/// account.</summary>
[Parallelizable]
public class GetAccountAdvisoryFeeScheduleTests : TestBase
{
    private static string Rates(Guid accountId) => $"/accounts/{accountId}/advisory-fee-schedule";

    [Test]
    public async Task TheScheduleThatAppliesToday_AndThePendingRowsOfTheCurrency_ByFirstDay()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var admin = world.Nominated.TenantAdmin.AccessToken;
        var later = await CreateScheduleAsync(admin, "NZD", Today.AddDays(20), null, AdvisoryFeeHttp.S1);
        var sooner = await CreateScheduleAsync(admin, "NZD", Today.AddDays(10), null, AdvisoryFeeHttp.S2);
        await CreateScheduleAsync(admin, "USD", Today.AddDays(5));

        var rates = await GetAsync(world.Nominated.CustomerToken.AccessToken, Rates(world.AccountId));

        rates.EnumerateObject().Select(property => property.Name).ShouldBe(["currency", "current", "upcoming"]);
        rates.GetProperty("currency").GetString().ShouldBe("NZD");
        var current = rates.GetProperty("current");
        current.EnumerateObject().Select(property => property.Name).ShouldBe(["id", "effectiveFrom", "bands"]);
        current.GetProperty("id").GetGuid().ShouldBe(world.S2Id);
        current.GetProperty("effectiveFrom").GetString().ShouldBe(Day(2, 8).ToString("yyyy-MM-dd"));
        current.GetProperty("bands").EnumerateArray()
            .Select(band => (band.GetProperty("from").GetDecimal(), band.GetProperty("ratePercent").GetDecimal()))
            .ShouldBe([(0m, 0.9m), (500000m, 0.7m), (1000000m, 0.5m)]);
        rates.GetProperty("upcoming").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ShouldBe([sooner, later]);
    }

    /// <summary>R5, R27: a row is current from its first day on, and upcoming the day before.</summary>
    [TestCase(1, false)]
    [TestCase(0, true)]
    [TestCase(-1, true)]
    public async Task ARowIsCurrent_FromItsFirstDay(int daysFromToday, bool current)
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var admin = world.Nominated.TenantAdmin.AccessToken;
        var id = await CreateScheduleAsync(admin, "NZD", Today.AddDays(1));
        await MoveEffectiveFromAsync(id, Today.AddDays(daysFromToday));

        var rates = await GetAsync(admin, Rates(world.AccountId));

        rates.GetProperty("current").GetProperty("id").GetGuid().ShouldBe(current ? id : world.S2Id);
        rates.GetProperty("upcoming").EnumerateArray().Select(row => row.GetProperty("id").GetGuid())
            .ShouldBe(current ? new List<Guid>() : [id]);
    }

    [Test]
    public async Task AnExternalAccount_HasNoCurrentAndNoUpcoming_AndAClosedOneAnswersAsAnOpenOne()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var admin = world.Nominated.TenantAdmin.AccessToken;
        var external = await CustodialHttp.OpenExternalAsync(admin, world.Nominated.Customer.PublicId, currency: "NZD");
        var pending = await CreateScheduleAsync(admin, "NZD", Today.AddDays(10));

        var rates = await GetAsync(admin, Rates(external));
        rates.GetProperty("currency").GetString().ShouldBe("NZD");
        rates.GetProperty("current").ValueKind.ShouldBe(JsonValueKind.Null);
        rates.GetProperty("upcoming").GetArrayLength().ShouldBe(0);

        await AccountClosureHttp.RequestAsync(admin, world.AccountId);
        var closed = await GetAsync(admin, Rates(world.AccountId));
        closed.GetProperty("current").GetProperty("id").GetGuid().ShouldBe(world.S2Id);
        closed.GetProperty("upcoming").EnumerateArray().Select(row => row.GetProperty("id").GetGuid()).ShouldBe([pending]);
    }

    [Test]
    public async Task ACurrencyWithNoSchedule_HasNoCurrent()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var admin = world.Nominated.TenantAdmin.AccessToken;
        var usd = await InterestHttp.OpenCustodialAsync(world.TenantId, admin, world.Nominated.Customer.PublicId);

        var rates = await GetAsync(admin, Rates(usd));

        rates.GetProperty("currency").GetString().ShouldBe("USD");
        rates.GetProperty("current").ValueKind.ShouldBe(JsonValueKind.Null);
        rates.GetProperty("upcoming").GetArrayLength().ShouldBe(0);
    }

    /// <summary>R1: an Adviser and a Customer who may not read the Account, another Tenant and a missing id → 404.</summary>
    [Test]
    public async Task AnAccountTheCallerMayNotRead_Returns404()
    {
        var world = await AdvisoryFeeWorld.CreateAsync();
        var south = await AdvisoryFeeWorld.CreateAsync("South Advisory", "south-advisory");
        var olga = await InterestHttp.OpenCustodialAsync(
            world.TenantId, world.Nominated.TenantAdmin.AccessToken, world.Nominated.OtherCustomer.PublicId, "NZD");

        (await GetAsync(world.Nominated.AdviserToken.AccessToken, Rates(world.AccountId)))
            .GetProperty("current").GetProperty("id").GetGuid().ShouldBe(world.S2Id);
        (await Send(HttpMethod.Get, Rates(world.AccountId), world.Nominated.OtherCustomerToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Rates(olga), world.Nominated.AdviserToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Rates(world.AccountId), south.Nominated.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Rates(Guid.NewGuid()), world.Nominated.TenantAdmin.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, Rates(world.AccountId), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
