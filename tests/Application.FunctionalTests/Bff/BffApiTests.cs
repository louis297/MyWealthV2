extern alias BffHost;

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace MyWealthV2.Application.FunctionalTests.Bff;

public class BffApiTests
{
    private const string RequestHeader = "X-MyWealth-Request";

    private RecordingWebApi _api = null!;
    private BffFactory _factory = null!;
    private HttpClient _bff = null!;
    private HttpClient _identity = null!;
    private string _sessionCookie = "";

    [OneTimeSetUp]
    public async Task Start()
    {
        using var probe = FunctionalTestSetup.Identity.CreateClient();
        _api = new RecordingWebApi();
        _factory = new BffFactory(
            probe.BaseAddress!.ToString(),
            FunctionalTestSetup.Identity.Server.CreateHandler(),
            api: _api,
            apiBaseAddress: FunctionalTestSetup.WebClient.BaseAddress!.ToString());
        _bff = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        _identity = FunctionalTestSetup.Identity.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        await RegisterBffOriginAsync();
        await TestApp.ResetState();
        await FunctionalTestSetup.ReseedAsync();
        _sessionCookie = await SignInAsync();
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        _bff.Dispose();
        _identity.Dispose();
        await _factory.DisposeAsync();
    }

    [SetUp]
    public void ClearCalls() => _api.Calls.Clear();

    [Test]
    public async Task NoCookie_OnUsersMe_Is401NotRedirect()
    {
        var response = await _bff.GetAsync("/api/users/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("title").GetString().ShouldBe("Unauthorized");
        json.RootElement.TryGetProperty("code", out _).ShouldBeFalse();
        _api.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Session_ProxiesUsersMe_WithBearerAndNoBrowserCookie()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer browser-token");
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var call = _api.Calls.Single();
        call.Path.ShouldBe("/users/me");
        call.HasCookie.ShouldBeFalse();
        call.Authorization.ShouldNotBeNull();
        call.Authorization.ShouldStartWith("Bearer ");
        call.Authorization.ShouldNotContain("browser-token");
        call.Accept.ShouldContain("application/json");
    }

    [Test]
    public async Task MutatingCall_WithoutRequestHeader_Is400AndNotForwarded()
    {
        var before = _api.Calls.Count;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/customers");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _api.Calls.Count.ShouldBe(before);
    }

    [Test]
    public async Task MutatingCall_ForwardsIdempotencyKeyAndContentType()
    {
        _api.Scripts["/users/customers"] = (HttpStatusCode.Created, """{"id":"cust"}""");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/customers");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        request.Headers.TryAddWithoutValidation(RequestHeader, "1");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "key-1");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"id":"cust"}""");
        var call = _api.Calls.Single(item => item.Path == "/users/customers");
        call.IdempotencyKey.ShouldBe("key-1");
        call.ContentType.ShouldNotBeNull();
        call.ContentType.ShouldContain("application/json");
        call.HasCookie.ShouldBeFalse();
    }

    [Test]
    public async Task NoContentResponse_IsProxiedAs204WithAnEmptyBody()
    {
        _api.Scripts["/portfolios/no-content"] = (HttpStatusCode.NoContent, "");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/portfolios/no-content");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Get_DoesNotRequireRequestHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/currencies");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        _api.Scripts["/currencies"] = (HttpStatusCode.OK, "[]");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _api.Calls.ShouldContain(call => call.Path == "/currencies");
    }

    [Test]
    public async Task Session_ProxiesCountries()
    {
        // bff-adviser-portal R20 and §8.3: the forms of a due diligence record and of a document choose a country.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/countries");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        _api.Scripts["/countries"] = (HttpStatusCode.OK, """[{"code":"NZ","name":"New Zealand"}]""");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""[{"code":"NZ","name":"New Zealand"}]""");
        _api.Calls.ShouldContain(call => call.Path == "/countries");
    }

    [Test]
    public async Task Session_ProxiesScreeningHits()
    {
        // adviser-portal-due-diligence-screening S1 (bff-adviser-portal §8.3): the list of the firm's hits and the two
        // counts call /screening-hits.
        const string body = """{"items":[],"page":1,"pageSize":1,"totalCount":0}""";
        _api.Scripts["/screening-hits"] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/screening-hits?status=Open,NotAMatchProposed&pageSize=1");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == "/screening-hits");
    }

    [Test]
    public async Task Session_ProxiesReviewReasons()
    {
        // adviser-portal-due-diligence-review S1 (bff-adviser-portal §8.3): the list of the firm's review reasons and its
        // count call /review-reasons.
        const string body = """{"items":[],"page":1,"pageSize":1,"totalCount":0}""";
        _api.Scripts["/review-reasons"] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/review-reasons?status=Open&pageSize=1");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == "/review-reasons");
    }

    [Test]
    public async Task Session_ProxiesMonitoringAlertsAndSuspicionRecords()
    {
        // adviser-portal-account-monitoring S1 (bff-adviser-portal §8.3): the alerts and the suspicion records of the firm
        // are read under /monitoring-alerts and /suspicion-records.
        const string body = """{"items":[],"page":1,"pageSize":1,"totalCount":0}""";
        _api.Scripts["/monitoring-alerts"] = (HttpStatusCode.OK, body);
        _api.Scripts["/suspicion-records"] = (HttpStatusCode.OK, body);

        foreach (var path in new[] { "/api/monitoring-alerts?status=Open&pageSize=1", "/api/suspicion-records?status=Open" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

            var response = await _bff.SendAsync(request);

            response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
            (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        }

        _api.Calls.ShouldContain(call => call.Path == "/monitoring-alerts" && call.Method == HttpMethod.Get);
        _api.Calls.ShouldContain(call => call.Path == "/suspicion-records" && call.Method == HttpMethod.Get);
    }

    [Test]
    public async Task Session_ProxiesTheWritesOfMonitoringAlertsAndSuspicionRecords()
    {
        // adviser-portal-account-monitoring S1: an alert by hand, a closing, a new suspicion record and its decision carry
        // their JSON body and the antiforgery header, as every write does.
        var id = Guid.NewGuid();
        _api.Scripts["/monitoring-alerts"] = (HttpStatusCode.Created, """{"id":"alert"}""");
        _api.Scripts["/monitoring-alerts/close"] = (HttpStatusCode.NoContent, "");
        _api.Scripts["/suspicion-records"] = (HttpStatusCode.Created, """{"id":"record"}""");
        _api.Scripts[$"/suspicion-records/{id}/decide"] = (HttpStatusCode.NoContent, "");

        foreach (var path in new[]
                 {
                     "/api/monitoring-alerts",
                     "/api/monitoring-alerts/close",
                     "/api/suspicion-records",
                     $"/api/suspicion-records/{id}/decide"
                 })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            request.Headers.TryAddWithoutValidation(RequestHeader, "1");
            request.Content = new StringContent("""{"note":"Sample data."}""", System.Text.Encoding.UTF8, "application/json");

            var response = await _bff.SendAsync(request);

            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        foreach (var path in new[] { "/monitoring-alerts", "/monitoring-alerts/close", "/suspicion-records", $"/suspicion-records/{id}/decide" })
        {
            var call = _api.Calls.Single(item => item.Path == path && item.Method == HttpMethod.Post);
            call.ContentType.ShouldNotBeNull();
            call.ContentType.ShouldContain("application/json");
        }
    }

    [Test]
    public async Task Session_ProxiesRelianceArrangements()
    {
        // adviser-portal-due-diligence-reliance S1 (bff-adviser-portal §8.3): the reliance arrangements of the firm are
        // read under /reliance-arrangements.
        const string body = """{"items":[],"page":1,"pageSize":20,"totalCount":0}""";
        _api.Scripts["/reliance-arrangements"] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/reliance-arrangements?status=InForce&page=1&pageSize=20");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == "/reliance-arrangements" && call.Method == HttpMethod.Get);
    }

    [Test]
    public async Task Session_ProxiesTheAdviceRecordsOfTheFirm()
    {
        // adviser-portal-advice-records S1 (bff-adviser-portal §8.3): the advice records in the caller's scope are read under
        // /advice-records.
        const string body = """{"items":[],"page":1,"pageSize":20,"totalCount":0}""";
        _api.Scripts["/advice-records"] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/advice-records?status=Given&page=1&pageSize=20");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == "/advice-records" && call.Method == HttpMethod.Get);
    }

    [Test]
    public async Task Session_ProxiesTheAdviceReviewReasonsOfTheFirm()
    {
        // adviser-portal-advice-records S1 (bff-adviser-portal §8.3), advice-review R43: the advice review reasons in the
        // caller's scope are read under /advice-review-reasons.
        const string body = """{"items":[],"page":1,"pageSize":1,"totalCount":0}""";
        _api.Scripts["/advice-review-reasons"] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/advice-review-reasons?status=Open&pageSize=1");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == "/advice-review-reasons" && call.Method == HttpMethod.Get);
    }

    [Test]
    public async Task Session_ProxiesTheWritesOfRelianceArrangements()
    {
        // adviser-portal-due-diligence-reliance S1: a new arrangement, a change and an end carry their JSON body and the
        // antiforgery header, as every write does.
        var id = Guid.NewGuid();
        _api.Scripts["/reliance-arrangements"] = (HttpStatusCode.Created, """{"id":"arrangement"}""");
        _api.Scripts[$"/reliance-arrangements/{id}"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/reliance-arrangements/{id}/end"] = (HttpStatusCode.NoContent, "");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Post, "/reliance-arrangements"),
                     (HttpMethod.Put, $"/reliance-arrangements/{id}"),
                     (HttpMethod.Post, $"/reliance-arrangements/{id}/end")
                 })
        {
            using var request = new HttpRequestMessage(method, "/api" + path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            request.Headers.TryAddWithoutValidation(RequestHeader, "1");
            request.Content = new StringContent("""{"note":"Sample data."}""", System.Text.Encoding.UTF8, "application/json");

            var response = await _bff.SendAsync(request);

            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
            var call = _api.Calls.Single(item => item.Path == path && item.Method == method);
            call.ContentType.ShouldNotBeNull();
            call.ContentType.ShouldContain("application/json");
        }
    }

    [Test]
    public async Task Session_ProxiesNetWorthAndCustomerNetWorth()
    {
        var customerId = Guid.NewGuid();
        _api.Scripts["/net-worth"] = (HttpStatusCode.OK, """{"currencies":[]}""");
        _api.Scripts[$"/users/customers/{customerId}/net-worth"] = (HttpStatusCode.OK, """{"currencies":[]}""");

        using var firm = new HttpRequestMessage(HttpMethod.Get, "/api/net-worth");
        firm.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var firmResponse = await _bff.SendAsync(firm);
        firmResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await firmResponse.Content.ReadAsStringAsync()).ShouldBe("""{"currencies":[]}""");
        _api.Calls.ShouldContain(call => call.Path == "/net-worth");

        using var one = new HttpRequestMessage(HttpMethod.Get, $"/api/users/customers/{customerId}/net-worth");
        one.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var oneResponse = await _bff.SendAsync(one);
        oneResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        _api.Calls.ShouldContain(call => call.Path == $"/users/customers/{customerId}/net-worth");
    }

    [Test]
    public async Task Session_ProxiesPortfolios()
    {
        _api.Scripts["/portfolios"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/portfolios");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Calls.ShouldContain(call => call.Path == "/portfolios");
    }

    [Test]
    public async Task Session_ProxiesFeeSchedules()
    {
        // bff-adviser-portal amendment 2026-11-15: /fees is on the prefix allow-list.
        _api.Scripts["/fees/trade-schedules"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":100,"totalCount":0}""");

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/fees/trade-schedules?pageSize=100");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"items":[],"page":1,"pageSize":100,"totalCount":0}""");
        _api.Calls.ShouldContain(call => call.Path == "/fees/trade-schedules");
    }

    [Test]
    public async Task Session_ProxiesStatementLines_ReadsAndActions()
    {
        // bff-adviser-portal amendment 2026-11-20 (deposit-matching): /statement-lines is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/statement-lines"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/statement-lines/{id}/ignore"] = (HttpStatusCode.NoContent, "");

        using var list = new HttpRequestMessage(HttpMethod.Get, "/api/statement-lines?status=Unmatched");
        list.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var listed = await _bff.SendAsync(list);
        using var ignore = new HttpRequestMessage(HttpMethod.Post, $"/api/statement-lines/{id}/ignore");
        ignore.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        ignore.Headers.TryAddWithoutValidation(RequestHeader, "1");
        ignore.Content = new StringContent("""{"note":"Bank interest","rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
        var ignored = await _bff.SendAsync(ignore);

        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        ignored.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _api.Calls.ShouldContain(call => call.Path == "/statement-lines");
        _api.Calls.ShouldContain(call => call.Path == $"/statement-lines/{id}/ignore");
    }

    [Test]
    public async Task Session_ProxiesBankReconciliations_ReadsAndRunNow()
    {
        // bff-adviser-portal amendment 2026-11-21 (bank reconciliation): /bank-reconciliations is on the prefix allow-list.
        _api.Scripts["/bank-reconciliations/overview"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":1,"totalCount":0}""");
        _api.Scripts["/bank-reconciliations"] = (HttpStatusCode.Created, """{"id":"3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33"}""");

        using var overview = new HttpRequestMessage(HttpMethod.Get, "/api/bank-reconciliations/overview");
        overview.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var read = await _bff.SendAsync(overview);
        using var run = new HttpRequestMessage(HttpMethod.Post, "/api/bank-reconciliations");
        run.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        run.Headers.TryAddWithoutValidation(RequestHeader, "1");
        run.Content = new StringContent("""{"clientMoneyAccountId":"8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11"}""", System.Text.Encoding.UTF8, "application/json");
        var ran = await _bff.SendAsync(run);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        ran.StatusCode.ShouldBe(HttpStatusCode.Created);
        _api.Calls.ShouldContain(call => call.Path == "/bank-reconciliations/overview");
        _api.Calls.ShouldContain(call => call.Path == "/bank-reconciliations");
    }

    [Test]
    public async Task Session_ProxiesInterest_RateSchedulesAndRuns()
    {
        // bff-adviser-portal amendment 2026-11-22 (interest): /interest is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/interest/rate-schedules"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":100,"totalCount":0}""");
        _api.Scripts[$"/interest/rate-schedules/{id}"] = (HttpStatusCode.NoContent, "");
        _api.Scripts["/interest/runs"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");

        using var list = new HttpRequestMessage(HttpMethod.Get, "/api/interest/rate-schedules?pageSize=100");
        list.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var read = await _bff.SendAsync(list);
        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/api/interest/rate-schedules/{id}");
        delete.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        delete.Headers.TryAddWithoutValidation(RequestHeader, "1");
        var deleted = await _bff.SendAsync(delete);
        using var runs = new HttpRequestMessage(HttpMethod.Get, "/api/interest/runs");
        runs.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var runsRead = await _bff.SendAsync(runs);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        runsRead.StatusCode.ShouldBe(HttpStatusCode.OK);
        _api.Calls.ShouldContain(call => call.Path == "/interest/rate-schedules");
        _api.Calls.ShouldContain(call => call.Path == $"/interest/rate-schedules/{id}");
        _api.Calls.ShouldContain(call => call.Path == "/interest/runs");
    }

    [Test]
    public async Task Session_ProxiesCorporateActions_ReadsAndActions()
    {
        // bff-adviser-portal amendment 2026-11-22 (corporate actions): /corporate-actions is on the prefix allow-list;
        // /corporate-action-announcements is a Back Office route and is not.
        var id = Guid.NewGuid();
        _api.Scripts["/corporate-actions"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/corporate-actions/{id}/apply"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/corporate-actions/{id}"] = (HttpStatusCode.NoContent, "");

        using var list = new HttpRequestMessage(HttpMethod.Get, "/api/corporate-actions?status=Announced");
        list.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var read = await _bff.SendAsync(list);
        using var apply = new HttpRequestMessage(HttpMethod.Post, $"/api/corporate-actions/{id}/apply");
        apply.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        apply.Headers.TryAddWithoutValidation(RequestHeader, "1");
        apply.Content = new StringContent("""{"rowVersion":"AAAAAAAAB9E="}""", System.Text.Encoding.UTF8, "application/json");
        var applied = await _bff.SendAsync(apply);
        using var update = new HttpRequestMessage(HttpMethod.Put, $"/api/corporate-actions/{id}");
        update.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        update.Headers.TryAddWithoutValidation(RequestHeader, "1");
        update.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        var updated = await _bff.SendAsync(update);
        using var announcements = new HttpRequestMessage(HttpMethod.Get, "/api/corporate-action-announcements");
        announcements.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        var refused = await _bff.SendAsync(announcements);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        applied.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        updated.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        _api.Calls.ShouldContain(call => call.Path == "/corporate-actions");
        _api.Calls.ShouldContain(call => call.Path == $"/corporate-actions/{id}/apply");
        _api.Calls.ShouldNotContain(call => call.Path == "/corporate-action-announcements");
    }

    [Test]
    public async Task Session_ProxiesNominatedBankAccountsAndWithdrawals_ReadsAndActions()
    {
        // bff-adviser-portal amendment 2026-11-20 (withdrawals): /nominated-bank-accounts and /withdrawals are on the
        // prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/nominated-bank-accounts"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/nominated-bank-accounts/{id}/verify"] = (HttpStatusCode.NoContent, "");
        _api.Scripts["/withdrawals"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/withdrawals/{id}/approve"] = (HttpStatusCode.NoContent, "");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/nominated-bank-accounts?status=Pending"),
                     (HttpMethod.Post, $"/api/nominated-bank-accounts/{id}/verify"),
                     (HttpMethod.Get, "/api/withdrawals?status=Requested"),
                     (HttpMethod.Post, $"/api/withdrawals/{id}/approve")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method == HttpMethod.Post)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"note":"Checked","rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/nominated-bank-accounts");
        _api.Calls.ShouldContain(call => call.Path == $"/nominated-bank-accounts/{id}/verify");
        _api.Calls.ShouldContain(call => call.Path == "/withdrawals");
        _api.Calls.ShouldContain(call => call.Path == $"/withdrawals/{id}/approve");
    }

    [Test]
    public async Task Session_ProxiesOrders_ReadsPreviewPlaceAndCancel()
    {
        // bff-adviser-portal amendment 2026-11-23 (orders): /orders is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/orders"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts["/orders/preview"] = (HttpStatusCode.OK, "{}");
        _api.Scripts[$"/orders/{id}"] = (HttpStatusCode.OK, "{}");
        _api.Scripts[$"/orders/{id}/cancel"] = (HttpStatusCode.NoContent, "");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/orders?status=Working"),
                     (HttpMethod.Get, $"/api/orders/{id}"),
                     (HttpMethod.Post, "/api/orders/preview"),
                     (HttpMethod.Post, $"/api/orders/{id}/cancel")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method == HttpMethod.Post)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"note":null,"rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/orders");
        _api.Calls.ShouldContain(call => call.Path == $"/orders/{id}");
        _api.Calls.ShouldContain(call => call.Path == "/orders/preview");
        _api.Calls.ShouldContain(call => call.Path == $"/orders/{id}/cancel");
    }

    [Test]
    public async Task Session_ProxiesMigrationBatches_ReadsCreateReplaceAndActions()
    {
        // bff-adviser-portal amendment 2026-11-24 (migration batches): /migration-batches is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/migration-batches"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/migration-batches/{id}"] = (HttpStatusCode.OK, "{}");
        foreach (var action in new[] { "submit", "return", "cancel", "post" })
        {
            _api.Scripts[$"/migration-batches/{id}/{action}"] = (HttpStatusCode.NoContent, "");
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/migration-batches?status=Draft,Submitted"),
                     (HttpMethod.Get, $"/api/migration-batches/{id}"),
                     (HttpMethod.Post, "/api/migration-batches"),
                     (HttpMethod.Put, $"/api/migration-batches/{id}"),
                     (HttpMethod.Post, $"/api/migration-batches/{id}/submit"),
                     (HttpMethod.Post, $"/api/migration-batches/{id}/return"),
                     (HttpMethod.Post, $"/api/migration-batches/{id}/cancel"),
                     (HttpMethod.Post, $"/api/migration-batches/{id}/post")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method != HttpMethod.Get)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/migration-batches");
        _api.Calls.ShouldContain(call => call.Path == $"/migration-batches/{id}");
        _api.Calls.ShouldContain(call => call.Path == $"/migration-batches/{id}/post");
    }

    [Test]
    public async Task Session_ProxiesInKindTransfersCustodyMovementsAndCustodianReconciliations()
    {
        // in-kind-transfers §9 (bff-adviser-portal R20): the three prefixes are on the allow-list.
        var id = Guid.NewGuid();
        var empty = """{"items":[],"page":1,"pageSize":20,"totalCount":0}""";
        _api.Scripts["/in-kind-transfers"] = (HttpStatusCode.OK, empty);
        _api.Scripts[$"/in-kind-transfers/{id}"] = (HttpStatusCode.OK, "{}");
        foreach (var action in new[] { "approve", "reject", "cancel", "set-aside" })
        {
            _api.Scripts[$"/in-kind-transfers/{id}/{action}"] = (HttpStatusCode.NoContent, "");
        }

        _api.Scripts["/custody-movements"] = (HttpStatusCode.OK, empty);
        _api.Scripts[$"/custody-movements/{id}/ignore"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/custody-movements/{id}/reopen"] = (HttpStatusCode.NoContent, "");
        _api.Scripts["/custodian-reconciliations/overview"] = (HttpStatusCode.OK, empty);
        _api.Scripts["/custodian-reconciliations"] = (HttpStatusCode.OK, empty);
        _api.Scripts[$"/custodian-reconciliations/{id}"] = (HttpStatusCode.OK, "{}");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/in-kind-transfers?status=Requested,Approved,Sent"),
                     (HttpMethod.Get, $"/api/in-kind-transfers/{id}"),
                     (HttpMethod.Post, "/api/in-kind-transfers"),
                     (HttpMethod.Post, $"/api/in-kind-transfers/{id}/approve"),
                     (HttpMethod.Post, $"/api/in-kind-transfers/{id}/reject"),
                     (HttpMethod.Post, $"/api/in-kind-transfers/{id}/cancel"),
                     (HttpMethod.Post, $"/api/in-kind-transfers/{id}/set-aside"),
                     (HttpMethod.Get, "/api/custody-movements?status=Unmatched"),
                     (HttpMethod.Post, $"/api/custody-movements/{id}/ignore"),
                     (HttpMethod.Post, $"/api/custody-movements/{id}/reopen"),
                     (HttpMethod.Get, "/api/custodian-reconciliations/overview"),
                     (HttpMethod.Get, "/api/custodian-reconciliations"),
                     (HttpMethod.Get, $"/api/custodian-reconciliations/{id}"),
                     (HttpMethod.Post, "/api/custodian-reconciliations")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method != HttpMethod.Get)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/in-kind-transfers");
        _api.Calls.ShouldContain(call => call.Path == $"/in-kind-transfers/{id}/set-aside");
        _api.Calls.ShouldContain(call => call.Path == $"/custody-movements/{id}/ignore");
        _api.Calls.ShouldContain(call => call.Path == "/custodian-reconciliations/overview");
    }

    [Test]
    public async Task Session_ProxiesAdjustmentRequests()
    {
        // adjustment-review §8 (bff-adviser-portal): /adjustment-requests is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/adjustment-requests"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/adjustment-requests/{id}"] = (HttpStatusCode.OK, "{}");
        foreach (var action in new[] { "approve", "reject", "cancel" })
        {
            _api.Scripts[$"/adjustment-requests/{id}/{action}"] = (HttpStatusCode.NoContent, "");
        }

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/adjustment-requests?status=Requested"),
                     (HttpMethod.Get, $"/api/adjustment-requests/{id}"),
                     (HttpMethod.Post, "/api/adjustment-requests"),
                     (HttpMethod.Post, $"/api/adjustment-requests/{id}/approve"),
                     (HttpMethod.Post, $"/api/adjustment-requests/{id}/reject"),
                     (HttpMethod.Post, $"/api/adjustment-requests/{id}/cancel")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method != HttpMethod.Get)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/adjustment-requests");
        _api.Calls.ShouldContain(call => call.Path == $"/adjustment-requests/{id}");
        _api.Calls.ShouldContain(call => call.Path == $"/adjustment-requests/{id}/approve");
    }

    [Test]
    public async Task Session_ProxiesPeriodClose_AndPassesTheForbiddenOfWebApiThrough()
    {
        // period-close §9 (bff-adviser-portal §8.3): /period-close is on the prefix allow-list; the BFF does not filter
        // by role, so a caller without period-close.manage gets the 403 of webapi.
        var id = Guid.NewGuid();
        _api.Scripts["/period-close/changes"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/period-close/changes/{id}"] = (HttpStatusCode.Forbidden, "");

        foreach (var (method, path, expected) in new[]
                 {
                     (HttpMethod.Get, "/api/period-close/changes", HttpStatusCode.OK),
                     (HttpMethod.Post, "/api/period-close/changes", HttpStatusCode.OK),
                     (HttpMethod.Get, $"/api/period-close/changes/{id}", HttpStatusCode.Forbidden)
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method != HttpMethod.Get)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"closedThrough":"2026-03-31"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldBe(expected, path);
        }

        _api.Calls.Count(call => call.Path == "/period-close/changes").ShouldBe(2);
        _api.Calls.ShouldContain(call => call.Path == $"/period-close/changes/{id}");
    }

    [Test]
    public async Task Session_ProxiesLedgerReplaysAndTheLedgerCheck_AndPassesTheForbiddenOfWebApiThrough()
    {
        // tenant-admin-ledger-reads R16 (bff-adviser-portal §8.3): /ledger-replays is on the prefix allow-list and the
        // ledger check is under /tenants; the BFF does not filter by role or method, so the POST of a ledger repair
        // gets the 403 of webapi.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _api.Scripts["/ledger-replays"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/ledger-replays/{id}"] = (HttpStatusCode.OK, "{}");
        _api.Scripts[$"/tenants/{tenantId}/ledger-check"] = (HttpStatusCode.OK, "{}");
        foreach (var (method, path, expected) in new[]
                 {
                     (HttpMethod.Get, "/api/ledger-replays?page=1&pageSize=20", HttpStatusCode.OK),
                     (HttpMethod.Get, $"/api/ledger-replays/{id}", HttpStatusCode.OK),
                     (HttpMethod.Get, $"/api/tenants/{tenantId}/ledger-check", HttpStatusCode.OK)
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldBe(expected, path);
        }

        _api.Scripts["/ledger-replays"] = (HttpStatusCode.Forbidden, "");
        using var post = new HttpRequestMessage(HttpMethod.Post, "/api/ledger-replays");
        post.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        post.Headers.TryAddWithoutValidation(RequestHeader, "1");
        post.Content = new StringContent("""{"tenantId":null}""", System.Text.Encoding.UTF8, "application/json");
        (await _bff.SendAsync(post)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        _api.Calls.Count(call => call.Path == "/ledger-replays").ShouldBe(2);
        _api.Calls.ShouldContain(call => call.Path == $"/ledger-replays/{id}");
        _api.Calls.ShouldContain(call => call.Path == $"/tenants/{tenantId}/ledger-check");
    }

    [Test]
    public async Task Session_ProxiesRebalances_ReadsConfirmAndCancel()
    {
        // bff-adviser-portal amendment 2026-11-23 (rebalances): /rebalances is on the prefix allow-list.
        var id = Guid.NewGuid();
        _api.Scripts["/rebalances"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/rebalances/{id}"] = (HttpStatusCode.OK, "{}");
        _api.Scripts[$"/rebalances/{id}/confirm"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/rebalances/{id}/cancel"] = (HttpStatusCode.NoContent, "");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/rebalances?open=true"),
                     (HttpMethod.Get, $"/api/rebalances/{id}"),
                     (HttpMethod.Post, $"/api/rebalances/{id}/confirm"),
                     (HttpMethod.Post, $"/api/rebalances/{id}/cancel")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method == HttpMethod.Post)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/rebalances");
        _api.Calls.ShouldContain(call => call.Path == $"/rebalances/{id}");
        _api.Calls.ShouldContain(call => call.Path == $"/rebalances/{id}/confirm");
        _api.Calls.ShouldContain(call => call.Path == $"/rebalances/{id}/cancel");
    }

    [Test]
    public async Task Session_ProxiesTradeSettlements_ReadsPayAndSetAside_AndTheResolveOfABrokenFill()
    {
        // bff-adviser-portal amendment 2026-11-23 (trade settlements): /trade-settlements is on the prefix allow-list.
        var id = Guid.NewGuid();
        var fillId = Guid.NewGuid();
        _api.Scripts["/trade-settlements"] = (HttpStatusCode.OK, """{"items":[],"page":1,"pageSize":20,"totalCount":0}""");
        _api.Scripts[$"/trade-settlements/{id}"] = (HttpStatusCode.OK, "{}");
        _api.Scripts[$"/trade-settlements/{id}/pay"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/trade-settlements/{id}/set-aside"] = (HttpStatusCode.NoContent, "");
        _api.Scripts[$"/orders/{id}/fills/{fillId}/resolve-break"] = (HttpStatusCode.NoContent, "");

        foreach (var (method, path) in new[]
                 {
                     (HttpMethod.Get, "/api/trade-settlements?open=true"),
                     (HttpMethod.Get, $"/api/trade-settlements/{id}"),
                     (HttpMethod.Post, $"/api/trade-settlements/{id}/pay"),
                     (HttpMethod.Post, $"/api/trade-settlements/{id}/set-aside"),
                     (HttpMethod.Post, $"/api/orders/{id}/fills/{fillId}/resolve-break")
                 })
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
            if (method == HttpMethod.Post)
            {
                request.Headers.TryAddWithoutValidation(RequestHeader, "1");
                request.Content = new StringContent("""{"note":"Note","rowVersion":"AAAA"}""", System.Text.Encoding.UTF8, "application/json");
            }

            var response = await _bff.SendAsync(request);
            response.StatusCode.ShouldNotBe(HttpStatusCode.NotFound, path);
        }

        _api.Calls.ShouldContain(call => call.Path == "/trade-settlements");
        _api.Calls.ShouldContain(call => call.Path == $"/trade-settlements/{id}");
        _api.Calls.ShouldContain(call => call.Path == $"/trade-settlements/{id}/pay");
        _api.Calls.ShouldContain(call => call.Path == $"/trade-settlements/{id}/set-aside");
        _api.Calls.ShouldContain(call => call.Path == $"/orders/{id}/fills/{fillId}/resolve-break");
    }

    [Test]
    public async Task Session_ProxiesTheFeePreviewPost()
    {
        _api.Scripts["/fees/trade-schedules/preview"] = (HttpStatusCode.OK, """{"currency":"NZD","items":[]}""");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/fees/trade-schedules/preview");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        request.Headers.TryAddWithoutValidation(RequestHeader, "1");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"currency":"NZD","items":[]}""");
        _api.Calls.ShouldContain(call => call.Path == "/fees/trade-schedules/preview" && call.Method == HttpMethod.Post);
    }

    /// <summary>adviser-portal-managed-funds S1, adviser-portal-fund-dealing S1 and fund-update R42, R43 (bff-adviser-portal §8.3).</summary>
    [TestCase("/managed-funds")]
    [TestCase("/dealing-instructions")]
    [TestCase("/dealing-funds")]
    [TestCase("/dealing-funds/3b9e1f0c-6a55-4b0e-9a7e-0f2f6f1f7a11/fund-updates")]
    [TestCase("/dealing-funds/3b9e1f0c-6a55-4b0e-9a7e-0f2f6f1f7a11/fund-updates/2028-03-31/download")]
    public async Task Session_ProxiesTheReadsOfAManagedFund(string path)
    {
        const string body = """{"items":[],"page":1,"pageSize":20,"totalCount":0}""";
        _api.Scripts[path] = (HttpStatusCode.OK, body);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api{path}?pageSize=20");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(body);
        _api.Calls.ShouldContain(call => call.Path == path);
    }

    [Test]
    public async Task Session_ProxiesAnInstruction_WithItsIdempotencyKey()
    {
        _api.Scripts["/dealing-instructions"] = (HttpStatusCode.Created, """{"id":"instruction"}""");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/dealing-instructions");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);
        request.Headers.TryAddWithoutValidation(RequestHeader, "1");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", "deal-1");
        request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        _api.Calls.Single(call => call.Path == "/dealing-instructions" && call.Method == HttpMethod.Post).IdempotencyKey.ShouldBe("deal-1");
    }

    [TestCase("/api/health")]
    [TestCase("/api/scalar")]
    public async Task UnknownApiPrefix_Is404AndNotForwarded(string path)
    {
        var before = _api.Calls.Count;
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("title").GetString().ShouldBe("Not Found");
        _api.Calls.Count.ShouldBe(before);
    }

    [Test]
    public async Task ProxiedErrorBody_IsCopied()
    {
        _api.Scripts["/users/missing"] = (HttpStatusCode.NotFound, """{"title":"missing-row"}""");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/missing");
        request.Headers.TryAddWithoutValidation("Cookie", _sessionCookie);

        var response = await _bff.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBe("""{"title":"missing-row"}""");
    }

    private async Task RegisterBffOriginAsync()
    {
        using var scope = FunctionalTestSetup.Identity.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await manager.FindByClientIdAsync(Services.AdviserPortal)
            ?? throw new InvalidOperationException("adviser-portal is not registered.");
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application);
        descriptor.ClientSecret = AdviserPortalTestSecret.Value;
        var origin = _bff.BaseAddress!.ToString().TrimEnd('/');
        var redirect = new Uri(origin + "/signin-oidc");
        if (!descriptor.RedirectUris.Contains(redirect))
        {
            descriptor.RedirectUris.Add(redirect);
        }

        var postLogout = new Uri(origin + "/");
        if (!descriptor.PostLogoutRedirectUris.Contains(postLogout))
        {
            descriptor.PostLogoutRedirectUris.Add(postLogout);
        }

        await manager.UpdateAsync(application, descriptor);
    }

    private async Task<string> SignInAsync()
    {
        var login = await _bff.GetAsync("/bff/login?returnUrl=/customers");
        login.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var cookie = CookieHeader(login);
        var callback = await SignInUntilCallbackAsync(login.Headers.Location!);
        using var callbackRequest = new HttpRequestMessage(HttpMethod.Get, callback.PathAndQuery);
        callbackRequest.Headers.TryAddWithoutValidation("Cookie", cookie);
        var signedIn = await _bff.SendAsync(callbackRequest);
        signedIn.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return CookieHeader(signedIn);
    }

    private async Task<Uri> SignInUntilCallbackAsync(Uri authorize)
    {
        var url = authorize.IsAbsoluteUri ? authorize.PathAndQuery : authorize.ToString();
        for (var i = 0; i < 8; i++)
        {
            var response = await _identity.GetAsync(url);
            if ((int)response.StatusCode is < 300 or >= 400)
            {
                var body = await response.Content.ReadAsStringAsync();
                throw new InvalidOperationException($"Authorize did not reach hosted login. {(int)response.StatusCode} {body}");
            }

            var next = response.Headers.Location ?? throw new InvalidOperationException("Authorize redirect had no Location.");
            url = next.IsAbsoluteUri ? next.PathAndQuery : next.ToString();
            if (url.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        var loginHtml = await (await _identity.GetAsync(url)).Content.ReadAsStringAsync();
        var token = Regex.Match(loginHtml, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        if (string.IsNullOrEmpty(token))
        {
            token = Regex.Match(loginHtml, "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"").Groups[1].Value;
        }

        var staff = await BffStaffLogin.CreateAsync();

        using var form = new FormUrlEncodedContent(new Dictionary<string, string?>
        {
            ["Email"] = staff.Email,
            ["Password"] = BffStaffLogin.Password,
            ["TenantCode"] = staff.TenantCode,
            ["__RequestVerificationToken"] = token
        });
        var posted = await _identity.PostAsync(url, form);
        var callbackPrefix = _bff.BaseAddress!.ToString().TrimEnd('/') + "/signin-oidc";
        for (var i = 0; i < 8; i++)
        {
            if (posted.Headers.Location is not { } next)
            {
                var body = await posted.Content.ReadAsStringAsync();
                throw new InvalidOperationException($"Login did not return a code. {(int)posted.StatusCode} {body}");
            }

            var target = next.IsAbsoluteUri ? next : new Uri(_identity.BaseAddress!, next);
            if (target.AbsoluteUri.StartsWith(callbackPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return target;
            }

            posted.Dispose();
            posted = await _identity.GetAsync(target);
        }

        throw new InvalidOperationException("Authorize did not return a code.");
    }

    private static string CookieHeader(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            return "";
        }

        return string.Join("; ", values.Select(value => value.Split(';', 2)[0]));
    }
}
