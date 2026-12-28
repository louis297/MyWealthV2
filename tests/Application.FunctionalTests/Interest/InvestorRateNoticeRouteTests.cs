using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.Interest;

/// <summary>Fund-tax R1, R5 and R37 (docs/features/fund-tax.md): the investor rate notices of a Customer over HTTP, and what the tax
/// profile says of them.</summary>
[Parallelizable]
public class InvestorRateNoticeRouteTests : TestBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string Path(Guid customerId) => $"{TaxProfileHttp.Path(customerId)}/investor-rate-notices";

    private static Dictionary<string, object?> Body(decimal? ratePercent = 17.5m, DateOnly? notifiedOn = null) => new()
    {
        ["ratePercent"] = ratePercent,
        ["notifiedOn"] = (notifiedOn ?? Today).ToString("yyyy-MM-dd")
    };

    private static Task<HttpResponseMessage> PostAsync(string? token, Guid customerId, object body) =>
        TaxProfileHttp.Send(HttpMethod.Post, Path(customerId), token, body);

    private static async Task<Guid> RecordAsync(string token, Guid customerId, decimal ratePercent, DateOnly? notifiedOn = null)
    {
        var response = await PostAsync(token, customerId, Body(ratePercent, notifiedOn));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        var id = json.RootElement.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldEndWith(Path(customerId));
        return id;
    }

    private static async Task<JsonElement> ListAsync(string token, Guid customerId, string query = "")
    {
        var response = await TaxProfileHttp.Send(HttpMethod.Get, Path(customerId) + query, token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task ShouldRefuseAsync(string token, Guid customerId, object body, string field, string message)
    {
        var response = await PostAsync(token, customerId, body);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await CustodialHttp.ErrorsAsync(response))[field].ShouldBe([message]);
    }

    private static (decimal Rate, string? Basis) FundTaxRate(JsonElement item) =>
        (item.GetProperty("fundTaxRate").GetProperty("ratePercent").GetDecimal(), item.GetProperty("fundTaxRate").GetProperty("basis").GetString());

    private static decimal[] Rates(JsonElement item) =>
        item.GetProperty("investorRates").EnumerateArray().Select(rate => rate.GetDecimal()).ToArray();

    [Test]
    public async Task EachRole_GetsItsAnswer()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await AccountHttp.SignInSystemAdmin();
        var customer = world.Customer.PublicId;

        foreach (var (token, expected) in new[]
                 {
                     (null, HttpStatusCode.Unauthorized),
                     (system.AccessToken, HttpStatusCode.Forbidden),
                     (world.CustomerToken.AccessToken, HttpStatusCode.Forbidden)
                 })
        {
            (await PostAsync(token, customer, Body())).StatusCode.ShouldBe(expected);
            (await TaxProfileHttp.Send(HttpMethod.Get, Path(customer), token)).StatusCode.ShouldBe(expected);
        }
    }

    [Test]
    public async Task ACustomerOfAnotherAdviser_OfAnotherTenant_OrUnknown_Is404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        await TaxProfileHttp.SetAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId);

        foreach (var (token, id) in new[]
                 {
                     (north.AdviserToken.AccessToken, north.OtherCustomer.PublicId),
                     (north.AdviserToken.AccessToken, north.Adviser.PublicId),
                     (south.TenantAdmin.AccessToken, north.Customer.PublicId),
                     (south.AdviserToken.AccessToken, north.Customer.PublicId),
                     (north.TenantAdmin.AccessToken, Guid.NewGuid())
                 })
        {
            (await PostAsync(token, id, Body())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TaxProfileHttp.Send(HttpMethod.Get, Path(id), token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await ListAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task TheAssignedAdviser_AndATenantAdmin_RecordNotices_AndTheListHasTheLatestFirst()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, adviser, customer) = (world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(admin, customer);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var today = await RecordAsync(adviser, customer, 17.5m);
        var past = await RecordAsync(admin, customer, 28m, Today.AddDays(-400));
        var again = await RecordAsync(admin, customer, 10.5m);

        var list = await ListAsync(adviser, customer);
        (list.GetProperty("page").GetInt32(), list.GetProperty("pageSize").GetInt32(), list.GetProperty("totalCount").GetInt32()).ShouldBe((1, 20, 3));
        var items = list.GetProperty("items").EnumerateArray().ToList();
        items.Select(item => item.GetProperty("id").GetGuid()).ShouldBe([again, today, past]);
        items.Select(item => item.GetProperty("ratePercent").GetDecimal()).ShouldBe([10.5m, 17.5m, 28m]);
        items[2].GetProperty("notifiedOn").GetString().ShouldBe(Today.AddDays(-400).ToString("yyyy-MM-dd"));
        items[1].GetProperty("recordedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        items[0].GetProperty("recordedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        items[0].GetProperty("recordedAt").GetDateTimeOffset().ShouldBeGreaterThan(before);

        var second = await ListAsync(admin, customer, "?page=2&pageSize=2");
        second.GetProperty("totalCount").GetInt32().ShouldBe(3);
        second.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(past);
    }

    [TestCase("?page=0", "Page")]
    [TestCase("?pageSize=101", "PageSize")]
    public async Task APageOutsideTheBounds_Is400(string query, string field)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await TaxProfileHttp.Send(
            HttpMethod.Get, Path(world.Customer.PublicId) + query, world.TenantAdmin.AccessToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CustodialHttp.ErrorsAsync(response)).ShouldContainKey(field);
    }

    [Test]
    public async Task ANoticeThatIsNotValid_Is400_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(token, customer);

        await ShouldRefuseAsync(token, customer, Body(33m), "RatePercent", "RatePercent must be 0, 10.5, 17.5 or 28.");
        await ShouldRefuseAsync(token, customer, Body(0m), "RatePercent", "RatePercent must be 10.5, 17.5 or 28 for an individual.");
        await ShouldRefuseAsync(token, customer, Body(notifiedOn: Today.AddDays(1)), "NotifiedOn", "NotifiedOn cannot be after today (UTC).");
        (await CustodialHttp.ErrorsAsync(await PostAsync(token, customer, new { }))).Keys.ShouldBe(["RatePercent", "NotifiedOn"], ignoreOrder: true);
        foreach (var field in new[] { "tenantId", "customerId", "id" })
        {
            var body = Body();
            body[field] = Guid.NewGuid();
            (await PostAsync(token, customer, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest, field);
        }

        (await ListAsync(token, customer)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task TheProfile_DecidesWhetherARateCanBeNotified()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);

        await ShouldRefuseAsync(token, customer, Body(), "RatePercent", "A rate can be notified only when the IRD number is held.");
        await TaxProfileHttp.SetAsync(token, customer, "Overseas", true, null);
        await ShouldRefuseAsync(token, customer, Body(), "RatePercent", "An overseas customer is taxed at 28%.");
        await TaxProfileHttp.SetAsync(token, customer);
        await RecordAsync(token, customer, 17.5m);
    }

    [Test]
    public async Task TheKindOfHolder_DecidesTheRates()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(token, customer, rwtRatePercent: null);
        Rates(await TaxProfileHttp.GetAsync(token, customer)).ShouldBe([10.5m, 17.5m, 28m]);

        await DueDiligenceHttp.SaveAsync(token, customer, EntityHttp.TrustBody());
        Rates(await TaxProfileHttp.GetAsync(token, customer)).ShouldBe([0m, 10.5m, 17.5m, 28m]);
        await RecordAsync(token, customer, 0m);

        await DueDiligenceHttp.SaveAsync(token, customer, EntityHttp.CompanyBody());
        Rates(await TaxProfileHttp.GetAsync(token, customer)).ShouldBe([0m]);
        await ShouldRefuseAsync(token, customer, Body(28m), "RatePercent", "RatePercent must be 0 for a company.");
        await RecordAsync(token, customer, 0m);
    }

    [Test]
    public async Task TheTaxProfile_ShowsTheRate_ToAStaffMember_AndToTheCustomer()
    {
        var world = await NominatedWorld.CreateAsync();
        var (admin, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var item = await TaxProfileHttp.GetAsync(admin, customer);
        item.GetProperty("investorRate").ValueKind.ShouldBe(JsonValueKind.Null);
        FundTaxRate(item).ShouldBe((28m, "NoIrdNumber"));

        await TaxProfileHttp.SetAsync(admin, customer);
        FundTaxRate(await TaxProfileHttp.GetAsync(admin, customer)).ShouldBe((28m, "NotNotified"));

        await RecordAsync(admin, customer, 10.5m, Today.AddDays(-1));
        await RecordAsync(admin, customer, 17.5m, Today.AddDays(-30));
        foreach (var read in new[]
                 {
                     await TaxProfileHttp.GetAsync(admin, customer),
                     await TaxProfileHttp.GetAsync(world.AdviserToken.AccessToken, customer),
                     await TaxProfileHttp.GetMineAsync(world.CustomerToken.AccessToken)
                 })
        {
            read.GetProperty("investorRate").GetProperty("ratePercent").GetDecimal().ShouldBe(10.5m);
            read.GetProperty("investorRate").GetProperty("notifiedOn").GetString().ShouldBe(Today.AddDays(-1).ToString("yyyy-MM-dd"));
            Rates(read).ShouldBe([10.5m, 17.5m, 28m]);
            FundTaxRate(read).ShouldBe((10.5m, "Notified"));
        }

        await TaxProfileHttp.SetAsync(admin, customer, "Overseas", true, null);
        item = await TaxProfileHttp.GetAsync(admin, customer);
        item.GetProperty("investorRate").GetProperty("ratePercent").GetDecimal().ShouldBe(10.5m);
        FundTaxRate(item).ShouldBe((28m, "NonResident"));
    }

    [Test]
    public async Task ANotice_MovesNoRowVersion_AndTheProfilesWriteMovesNoNotice()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(token, customer);
        var saved = await TaxProfileHttp.GetAsync(token, customer);

        await RecordAsync(token, customer, 28m);

        var after = await TaxProfileHttp.GetAsync(token, customer);
        after.GetProperty("rowVersion").GetString().ShouldBe(saved.GetProperty("rowVersion").GetString());
        after.GetProperty("updatedAt").GetDateTimeOffset().ShouldBe(saved.GetProperty("updatedAt").GetDateTimeOffset());
        await TaxProfileHttp.SetAsync(token, customer, rwtRatePercent: 33m);
        (await ListAsync(token, customer)).GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task ADisabledCustomer_MayHaveANoticeRecorded()
    {
        var world = await NominatedWorld.CreateAsync();
        var (token, customer) = (world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await TaxProfileHttp.SetAsync(token, customer);
        await BankFeedHttp.SetCustomerDisabledAsync(world.Customer.Id, true);

        await RecordAsync(token, customer, 28m);
    }
}
