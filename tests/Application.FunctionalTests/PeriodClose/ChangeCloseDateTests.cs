using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Infrastructure.Data;
using static MyWealthV2.Application.FunctionalTests.PeriodClose.PeriodCloseHttp;

namespace MyWealthV2.Application.FunctionalTests.PeriodClose;

/// <summary>Period-close R1, R2, R7–R12, R29, R34: who changes the close date, and example 3 through the API.</summary>
[Parallelizable]
public class ChangeCloseDateTests : TestBase
{
    private const string Note = "Sale of 20 March has the wrong quantity";

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect_OnEveryRoute()
    {
        foreach (var response in new[]
                 {
                     await ChangeAsync(null, new { closedThrough = "2026-03-31" }),
                     await AccountHttp.Send(HttpMethod.Get, Route, null),
                     await GetAsync(null, Guid.NewGuid())
                 })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            response.Headers.Location.ShouldBeNull();
        }
    }

    [Test]
    public async Task AdviserCustomerAndSystemAdmin_Return403_OnEveryRoute()
    {
        var (_, adviser, customer, tess) = await AccountHttp.SignInTenantAdmin();
        var record = await CloseAsync(tess.AccessToken, "2026-03-31");
        var ann = await FunctionalTestSetup.Oidc.SignInAsync(adviser.Email, "Password1!", "north-advisory");
        var ned = await TestApp.IssueAccessTokenAsync(customer);
        var system = await AccountHttp.SignInSystemAdmin();

        foreach (var token in new[] { ann.AccessToken, ned.AccessToken, system.AccessToken })
        {
            (await ChangeAsync(token, new { closedThrough = "2026-02-28", note = Note })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await AccountHttp.Send(HttpMethod.Get, Route, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await GetAsync(token, record)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe("2026-03-31");
    }

    [Test]
    public async Task ADisabledTenant_Returns403_OnEveryRoute()
    {
        var (tenant, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var record = await CloseAsync(tess.AccessToken, "2026-03-31");
        await TenantDisabler.DisableAsync(tenant.Id);

        (await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-04-30" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await AccountHttp.Send(HttpMethod.Get, Route, tess.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await GetAsync(tess.AccessToken, record)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ABodyOrAQueryThatNamesATenant_Returns400_AndChangesNothing()
    {
        var (tenant, _, _, tess) = await AccountHttp.SignInTenantAdmin();

        var body = await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-03-31", tenantId = tenant.PublicId });
        (await RefusalAsync(body, "TenantId")).ShouldNotBeEmpty();
        var query = await AccountHttp.Send(HttpMethod.Get, $"{Route}?tenantId={tenant.PublicId}", tess.AccessToken);
        (await RefusalAsync(query, "TenantId")).ShouldNotBeEmpty();

        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBeNull();
        (await ListAsync(tess.AccessToken)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task AnUnknownField_Returns400()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();

        (await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-03-31", kind = "Close" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBeNull();
    }

    [Test]
    public async Task Example3_ThroughTheApi_EachRequest_TheRecords_AndTheTenantItem()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var lastFinalDay = LastFinalDay();
        var afterIt = lastFinalDay.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var tooLate = await ChangeAsync(tess.AccessToken, new { closedThrough = afterIt });
        (await RefusalAsync(tooLate, "ClosedThrough")).ShouldBe([
            $"closedThrough cannot be later than {lastFinalDay:yyyy-MM-dd} (UTC), the last final day."
        ]);
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBeNull();

        var c1 = await CloseAsync(tess.AccessToken, "2026-03-31");
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe("2026-03-31");

        var again = await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-03-31" });
        (await RefusalAsync(again, "ClosedThrough")).ShouldBe(["The period is already closed through 2026-03-31."]);
        (await ListAsync(tess.AccessToken)).GetProperty("totalCount").GetInt32().ShouldBe(1);

        var noNote = await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-02-28" });
        (await RefusalAsync(noNote, "Note")).ShouldBe(["A note is required to move the close date back."]);
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe("2026-03-31");

        var c2 = await ReopenAsync(tess.AccessToken, "2026-02-28", Note);
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe("2026-02-28");

        var c3 = await CloseAsync(tess.AccessToken, "2026-03-31");
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe("2026-03-31");

        var list = await ListAsync(tess.AccessToken);
        list.GetProperty("totalCount").GetInt32().ShouldBe(3);
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([c3, c2, c1]);
        list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("kind").GetString())
            .ShouldBe(["Close", "Reopen", "Close"]);

        var response = await GetAsync(tess.AccessToken, c2);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        var item = json.RootElement;
        item.EnumerateObject().Select(property => property.Name).ShouldBe([
            "id", "kind", "closedThroughBefore", "closedThroughAfter", "note", "changedBy", "changedAt"
        ]);
        item.GetProperty("id").GetGuid().ShouldBe(c2);
        item.GetProperty("kind").GetString().ShouldBe("Reopen");
        item.GetProperty("closedThroughBefore").GetString().ShouldBe("2026-03-31");
        item.GetProperty("closedThroughAfter").GetString().ShouldBe("2026-02-28");
        item.GetProperty("note").GetString().ShouldBe(Note);
        item.GetProperty("changedBy").GetProperty("name").GetString().ShouldBe("Tess Admin");
        item.GetProperty("changedBy").GetProperty("id").GetGuid().ShouldBe(await PublicIdOfAsync("tess@north.example"));
        item.GetProperty("changedAt").GetDateTimeOffset().ShouldBeInRange(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(1));

        var first = list.GetProperty("items")[2];
        first.GetProperty("closedThroughBefore").ValueKind.ShouldBe(JsonValueKind.Null);
        first.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AReopeningToNull_OpensEverything_AndNullWithNoDate_IsRefused()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();

        var none = await ChangeAsync(tess.AccessToken, new { closedThrough = (string?)null, note = "Nothing" });
        (await RefusalAsync(none, "ClosedThrough")).ShouldBe(["No period is closed."]);

        await CloseAsync(tess.AccessToken, "2026-03-31");
        var open = await ReopenAsync(tess.AccessToken, null, "Open everything");

        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBeNull();
        using var json = JsonDocument.Parse(await (await GetAsync(tess.AccessToken, open)).Content.ReadAsStringAsync());
        json.RootElement.GetProperty("kind").GetString().ShouldBe("Reopen");
        json.RootElement.GetProperty("closedThroughAfter").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [TestCase("\"2026-02-30\"")]
    [TestCase("\"31/03/2026\"")]
    [TestCase("\"2026-03-31T00:00:00Z\"")]
    [TestCase("20260331")]
    [TestCase("true")]
    [TestCase(null)]
    public async Task ClosedThroughThatIsNotADate_OrMissing_Returns400(string? value)
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var body = value is null ? "{}" : $$"""{ "closedThrough": {{value}} }""";

        using var request = new HttpRequestMessage(HttpMethod.Post, Route);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tess.AccessToken);
        request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        var response = await FunctionalTestSetup.WebClient.SendAsync(request);

        (await RefusalAsync(response, "ClosedThrough")).ShouldBe(["closedThrough must be a date (yyyy-MM-dd) or null."]);
        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBeNull();
    }

    [Test]
    public async Task ANoteOf201Characters_Returns400_AndANoteIsTrimmed()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();

        var tooLong = await ChangeAsync(tess.AccessToken, new { closedThrough = "2026-03-31", note = new string('n', 201) });
        (await RefusalAsync(tooLong, "Note")).ShouldBe(["note must be 1 to 200 characters."]);

        var id = await ChangedAsync(tess.AccessToken, "2026-03-31", "  Quarter one  ");
        using var json = JsonDocument.Parse(await (await GetAsync(tess.AccessToken, id)).Content.ReadAsStringAsync());
        json.RootElement.GetProperty("note").GetString().ShouldBe("Quarter one");
    }

    [Test]
    public async Task TheLastFinalDay_IsAccepted()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var lastFinalDay = LastFinalDay().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        await CloseAsync(tess.AccessToken, lastFinalDay);

        (await ClosedThroughAsync(tess.AccessToken, "north-advisory")).ShouldBe(lastFinalDay);
    }

    [Test]
    public async Task TheTenantItem_CarriesClosedThrough_ForASystemAdminOnGetAndList()
    {
        var (tenant, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var system = await AccountHttp.SignInSystemAdmin();
        (await TenantItemAsync(system.AccessToken, $"/tenants/{tenant.PublicId}")).GetProperty("closedThrough").ValueKind
            .ShouldBe(JsonValueKind.Null);

        await CloseAsync(tess.AccessToken, "2026-03-31");

        (await TenantItemAsync(system.AccessToken, $"/tenants/{tenant.PublicId}")).GetProperty("closedThrough").GetString()
            .ShouldBe("2026-03-31");
        (await TenantItemAsync(system.AccessToken, "/tenants/by-code/north-advisory")).GetProperty("closedThrough").GetString()
            .ShouldBe("2026-03-31");
        var list = await TenantItemAsync(system.AccessToken, "/tenants?search=north&pageSize=100");
        list.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == tenant.PublicId)
            .GetProperty("closedThrough").GetString().ShouldBe("2026-03-31");
    }

    [Test]
    public async Task PutTenant_DoesNotTakeClosedThrough()
    {
        var (tenant, _, _, _) = await AccountHttp.SignInTenantAdmin();
        var system = await AccountHttp.SignInSystemAdmin();
        var item = await TenantItemAsync(system.AccessToken, $"/tenants/{tenant.PublicId}");

        var response = await AccountHttp.Send(HttpMethod.Put, $"/tenants/{tenant.PublicId}", system.AccessToken, new
        {
            name = "North Advisory",
            reportingCurrency = "NZD",
            rowVersion = item.GetProperty("rowVersion").GetString(),
            closedThrough = "2026-03-31"
        });

        // The body has no such field: it is not read, and only POST /period-close/changes changes the date (R29).
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await TenantItemAsync(system.AccessToken, $"/tenants/{tenant.PublicId}")).GetProperty("closedThrough").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TwoTenants_ACloseOfOne_LeavesTheOther_AndItsRecordIs404ForTheOther()
    {
        var (_, _, _, north) = await AccountHttp.SignInTenantAdmin();
        var (_, _, _, south) = await AccountHttp.SignInTenantAdmin(
            "South Advisory", "south-advisory", "sam@south.example", adviserEmail: "sue@south.example", customerEmail: "sid@south.example");

        var northRecord = await CloseAsync(north.AccessToken, "2026-03-31");

        (await ClosedThroughAsync(south.AccessToken, "south-advisory")).ShouldBeNull();
        (await GetAsync(south.AccessToken, northRecord)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ListAsync(south.AccessToken)).GetProperty("totalCount").GetInt32().ShouldBe(0);

        var southRecord = await CloseAsync(south.AccessToken, "2026-01-31");
        (await ClosedThroughAsync(north.AccessToken, "north-advisory")).ShouldBe("2026-03-31");
        (await GetAsync(north.AccessToken, southRecord)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ListAsync(north.AccessToken)).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid()).ShouldBe([northRecord]);
    }

    [Test]
    public async Task AMissingRecord_Returns404()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();

        (await GetAsync(tess.AccessToken, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task TheList_IsPaged()
    {
        var (_, _, _, tess) = await AccountHttp.SignInTenantAdmin();
        var c1 = await CloseAsync(tess.AccessToken, "2026-01-31");
        var c2 = await CloseAsync(tess.AccessToken, "2026-02-28");
        await CloseAsync(tess.AccessToken, "2026-03-31");

        var page = await ListAsync(tess.AccessToken, "?page=2&pageSize=2");

        page.GetProperty("totalCount").GetInt32().ShouldBe(3);
        page.GetProperty("page").GetInt32().ShouldBe(2);
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ShouldBe([c1]);
        (await ListAsync(tess.AccessToken, "?pageSize=2")).GetProperty("items")[1].GetProperty("id").GetGuid().ShouldBe(c2);
        (await AccountHttp.Send(HttpMethod.Get, $"{Route}?pageSize=101", tess.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<JsonElement> TenantItemAsync(string accessToken, string path)
    {
        var response = await AccountHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        return JsonDocument.Parse(content).RootElement.Clone();
    }

    private static async Task<Guid> PublicIdOfAsync(string email)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.DomainUsers.IgnoreQueryFilters().Where(user => user.Email == email).Select(user => user.PublicId).SingleAsync();
    }
}
