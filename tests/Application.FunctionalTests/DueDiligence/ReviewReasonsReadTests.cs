using System.Net;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R3, R36, R38: <c>GET …/due-diligence/review/reasons</c>, the reasons of a record that
/// the caller may read.</summary>
[Parallelizable]
public class ReviewReasonsReadTests : TestBase
{
    private const string StatusMessage = "Status must be Open or Closed.";

    private static async Task<NominatedWorld> ApprovedWorldAsync()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        return world;
    }

    [Test]
    public async Task TheReasons_AreListedNewestFirst_InTheEnvelope()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var first = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "First.");
        var second = await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer, "Second.");

        var page = await ReviewHttp.GetJsonAsync(world.AdviserToken.AccessToken, ReviewHttp.ReasonsPath(customer));

        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([second, first]);
        page.GetProperty("page").GetInt32().ShouldBe(1);
        page.GetProperty("pageSize").GetInt32().ShouldBe(20);
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task TheFilterOpen_ListsTheOpenReasons_AndClosedNone()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer);

        (await ReviewHttp.KindsAsync(world.AdviserToken.AccessToken, customer, "status=Open")).ShouldBe(["RaisedByPerson"]);
        (await ReviewHttp.KindsAsync(world.AdviserToken.AccessToken, customer, "status=Closed")).ShouldBeEmpty();
    }

    [TestCase("open")]
    [TestCase("Due")]
    [TestCase("Open,Closed")]
    public async Task AnUnknownStatus_IsRefusedAtStatus(string status)
    {
        var world = await ApprovedWorldAsync();

        var response = await DueDiligenceHttp.Send(HttpMethod.Get, $"{ReviewHttp.ReasonsPath(world.Customer.PublicId)}?status={status}",
            world.AdviserToken.AccessToken);

        (await DecisionHttp.ErrorsAtAsync(response, "Status")).ShouldBe([StatusMessage]);
    }

    [Test]
    public async Task ARatingThatLeftTheList_IsReadByATenantAdmin_AndNotByAnAdviser()
    {
        var world = await ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        await ReviewHttp.AddAsync(customer, ReviewHttp.RatingNotOnList());
        await ReviewHttp.RaiseAsync(world.AdviserToken.AccessToken, customer);

        (await ReviewHttp.KindsAsync(world.TenantAdmin.AccessToken, customer)).ShouldBe(["RaisedByPerson", "RiskRatingNotOnList"]);
        var adviser = await ReviewHttp.GetJsonAsync(world.AdviserToken.AccessToken, ReviewHttp.ReasonsPath(customer));
        adviser.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("kind").GetString()).ShouldBe(["RaisedByPerson"]);
        adviser.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ARatingThatLeftTheList_HasItsNameAsTheDetail()
    {
        var world = await ApprovedWorldAsync();
        await ReviewHttp.AddAsync(world.Customer.PublicId, ReviewHttp.RatingNotOnList("Elevated"));

        var item = (await ReviewHttp.ReasonsAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId)).ShouldHaveSingleItem();

        item.GetProperty("detail").GetProperty("riskRating").GetString().ShouldBe("Elevated");
        item.GetProperty("raisedBy").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        item.GetProperty("note").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Test]
    public async Task ACustomerWithNoRecord_HasNoReason()
    {
        var world = await NominatedWorld.CreateAsync();

        var page = await ReviewHttp.GetJsonAsync(world.AdviserToken.AccessToken, ReviewHttp.ReasonsPath(world.Customer.PublicId));

        page.GetProperty("items").GetArrayLength().ShouldBe(0);
        page.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task ASystemAdmin_Gets403()
    {
        var world = await ApprovedWorldAsync();
        var system = await Accounts.AccountHttp.SignInSystemAdmin();

        (await DueDiligenceHttp.Send(HttpMethod.Get, ReviewHttp.ReasonsPath(world.Customer.PublicId), system.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
