using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdviceRecords;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.AdviceReviews.AdviceReviewHttp;

namespace MyWealthV2.Application.FunctionalTests.AdviceReviews;

/// <summary>Advice-review R40: the list of what is due and why, for the Customers in the caller's scope.</summary>
[Parallelizable]
public class GetAdviceReviewReasonsTests : TestBase
{
    [Test]
    public async Task TheListOfTheFirm_IsOldestFirst_EachWithItsCustomer_AndTakesItsFilters()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var (ned, olga) = (world.Customer, world.OtherCustomer);
        var first = await RaiseAsync(admin, olga.PublicId);
        var second = await RaiseAsync(admin, ned.PublicId);
        var third = await RaiseAsync(admin, olga.PublicId);

        var lines = await AdviceHttp.LinesAsync(admin, Firm);

        IdsOf(lines).ShouldBe([first, second, third]);
        AdviceHttp.Names(lines[1]).ShouldBe([.. ItemNames, "customer"], ignoreOrder: true);
        AdviceHttp.Names(lines[1].GetProperty("customer")).ShouldBe(["id", "name"]);
        lines[1].GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(ned.PublicId);
        AdviceHttp.TextOf(lines[1].GetProperty("customer"), "name").ShouldBe(ned.Name);

        await ShouldListAsync("status=Open", first, second, third);
        await ShouldListAsync("status=Closed,Open", first, second, third);
        await ShouldListAsync("status=Closed");
        await ShouldListAsync("kind=RaisedByPerson,ScheduledReview", first, second, third);
        await ShouldListAsync("kind=ScheduledReview");
        await ShouldListAsync("kind=" + string.Join(',', AllKinds), first, second, third);
        await ShouldListAsync($"customerId={olga.PublicId}", first, third);
        await ShouldListAsync($"customerId={Guid.NewGuid()}");
        await ShouldListAsync("page=2&pageSize=2", third);
        var count = await GetAsync(admin, Firm + "?status=Open&pageSize=1");
        count.GetProperty("totalCount").GetInt32().ShouldBe(3);

        foreach (var (wrong, key) in new[]
                 {
                     ("status=open", "Status"), ("status=Open,Due", "Status"), ("status=", "Status"),
                     ("kind=RiskRatingNotOnList", "Kind"), ("kind=raisedByPerson", "Kind"), ("kind=9", "Kind")
                 })
        {
            var response = await AdviceHttp.Send(HttpMethod.Get, $"{Firm}?{wrong}", admin);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, wrong);
            (await response.Content.ReadAsStringAsync()).ShouldContain($"\"{key}\":[", customMessage: wrong);
        }

        async Task ShouldListAsync(string filter, params Guid[] ids) =>
            IdsOf(await AdviceHttp.LinesAsync(admin, $"{Firm}?{filter}")).ShouldBe(ids, filter);
    }

    [Test]
    public async Task EachCaller_ListsTheCustomersOfTheirScope()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var neds = await RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var olgas = await RaiseAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);
        var souths = await RaiseAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId);

        await ShouldListAsync(world.TenantAdmin.AccessToken, "", neds, olgas);
        await ShouldListAsync(officer, "", neds, olgas);
        await ShouldListAsync(world.AdviserToken.AccessToken, "", neds);
        await ShouldListAsync(south.AdviserToken.AccessToken, "", souths);
        await ShouldListAsync(world.AdviserToken.AccessToken, $"?customerId={world.OtherCustomer.PublicId}");
        await ShouldListAsync(world.TenantAdmin.AccessToken, $"?customerId={south.Customer.PublicId}");

        await AdviceHttp.Send(HttpMethod.Get, Firm, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { (await AccountHttp.SignInSystemAdmin()).AccessToken, world.CustomerToken.AccessToken })
        {
            await AdviceHttp.Send(HttpMethod.Get, Firm, token).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        static async Task ShouldListAsync(string token, string query, params Guid[] ids) =>
            IdsOf(await AdviceHttp.LinesAsync(token, Firm + query)).ShouldBe(ids, query);
    }
}
