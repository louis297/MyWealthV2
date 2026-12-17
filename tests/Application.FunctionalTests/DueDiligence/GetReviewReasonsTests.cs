using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Due-diligence-review R38, R39: <c>GET /review-reasons</c>, the reasons of the Customers in the caller's
/// scope.</summary>
[Parallelizable]
public class GetReviewReasonsTests : TestBase
{
    private const string Path = "/review-reasons";

    private const string StatusMessage = "Status must name one or more of Open and Closed, comma-separated.";

    private const string KindMessage =
        "Kind must name one or more of ScheduledReview, TaxResidencyChanged, BankAccountName, ScreeningMatch, EvidenceWithdrawn, RiskRatingNotOnList, RaisedByPerson, MonitoringAlert and RelianceEnded, comma-separated.";

    private static async Task<JsonElement> ListAsync(string accessToken, string query = "") =>
        await ReviewHttp.GetJsonAsync(accessToken, Path + (query.Length == 0 ? "" : "?" + query));

    private static async Task<Guid[]> IdsAsync(string accessToken, string query = "") =>
        (await ListAsync(accessToken, query)).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())
            .ToArray();

    /// <summary>Ned (Ann's) and Olga (Bob's) approved; a reason for Ned, then one for Olga, then a closed one for Ned,
    /// then a rating that left the list for Ned.</summary>
    private static async Task<(NominatedWorld World, Guid Ned, Guid Olga, Guid Closed, Guid Rating)> WorldAsync(
        string name = "North Advisory", string code = "north-advisory")
    {
        var world = await NominatedWorld.CreateAsync(name, code);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await DueDiligenceFixture.ApproveAsync(world.OtherCustomer.PublicId);
        var ned = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Ned.");
        var olga = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId, "Olga.");
        var closed = await ReviewHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Closed.");
        await ReviewDb.CloseAsync(closed);
        var rating = await ReviewHttp.AddAsync(world.Customer.PublicId, ReviewHttp.RatingNotOnList());
        return (world, ned, olga, closed, rating);
    }

    [Test]
    public async Task ATenantAdmin_ListsTheReasonsOfTheFirm_RaisedFirstAtTheTop_EachWithItsCustomer()
    {
        var (world, ned, olga, closed, rating) = await WorldAsync();

        var page = await ListAsync(world.TenantAdmin.AccessToken);

        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([ned, olga, closed, rating]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(4);
        var first = page.GetProperty("items")[0];
        first.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(world.Customer.PublicId);
        first.GetProperty("customer").GetProperty("name").GetString().ShouldBe(world.Customer.Name);
        first.GetProperty("kind").GetString().ShouldBe("RaisedByPerson");
        first.GetProperty("note").GetString().ShouldBe("Ned.");
    }

    [Test]
    public async Task TheFilters_StatusAndKind()
    {
        var (world, ned, olga, closed, rating) = await WorldAsync();
        var admin = world.TenantAdmin.AccessToken;

        (await IdsAsync(admin, "status=Open")).ShouldBe([ned, olga, rating]);
        (await IdsAsync(admin, "status=Closed")).ShouldBe([closed]);
        (await IdsAsync(admin, "status=Open,Closed")).ShouldBe([ned, olga, closed, rating]);
        (await IdsAsync(admin, "kind=RiskRatingNotOnList")).ShouldBe([rating]);
        (await IdsAsync(admin, "status=Open&kind=RaisedByPerson,ScheduledReview")).ShouldBe([ned, olga]);
    }

    [Test]
    public async Task AnAdviser_ListsOnlyTheirCustomers_AndOnlyTheKindsTheyMayRead()
    {
        var (world, ned, _, closed, _) = await WorldAsync();

        var page = await ListAsync(world.AdviserToken.AccessToken);

        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([ned, closed]);
        page.GetProperty("totalCount").GetInt32().ShouldBe(2);
    }

    [Test]
    public async Task TheList_IsTheCallersTenantOnly()
    {
        var (north, _, _, _, _) = await WorldAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await DueDiligenceFixture.ApproveAsync(south.Customer.PublicId);
        var southReason = await ReviewHttp.RaiseAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId);

        (await IdsAsync(south.TenantAdmin.AccessToken)).ShouldBe([southReason]);
        (await IdsAsync(north.TenantAdmin.AccessToken)).ShouldNotContain(southReason);
    }

    [TestCase("status=Due", "Status", StatusMessage)]
    [TestCase("status=open", "Status", StatusMessage)]
    [TestCase("kind=Address", "Kind", KindMessage)]
    [TestCase("kind=RaisedByPerson,Match", "Kind", KindMessage)]
    public async Task AnUnknownName_IsRefusedAtItsFilter(string query, string field, string message)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await DueDiligenceHttp.Send(HttpMethod.Get, $"{Path}?{query}", world.TenantAdmin.AccessToken);

        (await DecisionHttp.ErrorsAtAsync(response, field)).ShouldBe([message]);
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();

        (await DueDiligenceHttp.Send(HttpMethod.Get, Path, system.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DueDiligenceHttp.Send(HttpMethod.Get, Path, world.CustomerToken.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var anonymous = await DueDiligenceHttp.Send(HttpMethod.Get, Path, null);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
    }
}
