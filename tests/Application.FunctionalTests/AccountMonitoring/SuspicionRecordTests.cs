using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R1, R25 to R28: <c>/suspicion-records</c>.</summary>
[Parallelizable]
public class SuspicionRecordTests : TestBase
{
    private const string Grounds = "Deposit of 150,000 NZD two and a half times the expected deposits.";

    private static readonly string Today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    private static Task<HttpResponseMessage> OpenAsync(string token, Guid customerId, object? alerts = null, string? formedOn = null, string? grounds = Grounds) =>
        MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", token, new { customerId, formedOn = formedOn ?? Today, grounds, alerts });

    private static async Task<Guid> OpenedAsync(string token, Guid customerId, params Guid[] alerts) =>
        await MonitoringHttp.IdAsync(await OpenAsync(token, customerId, alerts));

    private static async Task<HttpResponseMessage> DecideAsync(string token, Guid id, object body) =>
        await MonitoringHttp.Send(HttpMethod.Post, $"/suspicion-records/{id}/decide", token, body);

    private static async Task<string> RowVersionAsync(string token, Guid id) =>
        (await MonitoringHttp.GetAsync(token, $"/suspicion-records/{id}")).GetProperty("rowVersion").GetString()!;

    private static async Task<object> ReportedAsync(string token, Guid id, string? reportedOn = null, string? reference = "SAMPLE-2027-0001", string? note = null) =>
        new { decision = "Reported", reportedOn = reportedOn ?? Today, reference, note, rowVersion = await RowVersionAsync(token, id) };

    private static async Task<object> NotReportedAsync(string token, Guid id, string? note = "No reasonable grounds once the sale agreement arrived.", string? reportedOn = null, string? reference = null) =>
        new { decision = "NotReported", reportedOn, reference, note, rowVersion = await RowVersionAsync(token, id) };

    [Test]
    public async Task ARecord_IsOpenedWithItsAlerts_AndItsItemHoldsWhatItKeeps_AndTheAlertNamesIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var first = await MonitoringHttp.RaisedAsync(admin, world.Customer.PublicId);
        var second = await MonitoringHttp.RaisedAsync(admin, world.Customer.PublicId);

        var id = await OpenedAsync(admin, world.Customer.PublicId, first, second);

        var item = await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{id}");
        item.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(world.Customer.PublicId);
        item.GetProperty("customer").GetProperty("name").GetString().ShouldBe(world.Customer.Name);
        item.GetProperty("formedOn").GetString().ShouldBe(Today);
        item.GetProperty("grounds").GetString().ShouldBe(Grounds);
        item.GetProperty("alerts").EnumerateArray().Select(alert => alert.GetGuid()).ShouldBe([first, second], ignoreOrder: true);
        item.GetProperty("openedBy").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.GetProperty("decision").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();
        (await MonitoringHttp.GetAsync(admin, $"/monitoring-alerts/{first}")).GetProperty("suspicionRecords").EnumerateArray()
            .Select(record => record.GetGuid()).ShouldBe([id]);
        (await MonitoringHttp.GetAsync(admin, $"/monitoring-alerts/{first}")).GetProperty("status").GetString().ShouldBe("Open");
    }

    [Test]
    public async Task ARecordNeedsNoAlert_AndACustomerMayHaveTwo()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;

        var first = await OpenedAsync(admin, world.Customer.PublicId);
        var second = await OpenedAsync(admin, world.Customer.PublicId);

        (await MonitoringHttp.IdsAsync(admin, $"/suspicion-records?customerId={world.Customer.PublicId}")).ShouldBe([second, first]);
    }

    [Test]
    public async Task AnAlertOfAnotherCustomer_AnUnknownAlert_ADayOutOfRange_AndNoGrounds_AreRefused_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var olgas = await MonitoringHttp.RaisedAsync(admin, world.OtherCustomer.PublicId);
        var customer = world.Customer.PublicId;

        (await MonitoringHttp.ErrorsAsync(await OpenAsync(admin, customer, new[] { olgas }), "Alerts")).Length.ShouldBe(1);
        (await MonitoringHttp.ErrorsAsync(await OpenAsync(admin, customer, new[] { Guid.NewGuid() }), "Alerts")).Length.ShouldBe(1);
        var later = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd");
        (await MonitoringHttp.ErrorsAsync(await OpenAsync(admin, customer, formedOn: later), "FormedOn")).Length.ShouldBe(1);
        (await MonitoringHttp.ErrorsAsync(await OpenAsync(admin, customer, formedOn: "1899-12-31"), "FormedOn")).Length.ShouldBe(1);
        (await MonitoringHttp.ErrorsAsync(await OpenAsync(admin, customer, grounds: " "), "Grounds")).Length.ShouldBe(1);
        var noDay = await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin, new { customerId = customer, grounds = Grounds });
        (await MonitoringHttp.ErrorsAsync(noDay, "FormedOn")).Length.ShouldBe(1);

        (await MonitoringHttp.IdsAsync(admin, "/suspicion-records")).ShouldBeEmpty();
    }

    [Test]
    public async Task Reported_KeepsTheDayAndTheReference_AndNotReported_TheNote()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var reported = await OpenedAsync(admin, world.Customer.PublicId);
        var notReported = await OpenedAsync(admin, world.Customer.PublicId);

        (await DecideAsync(admin, reported, await ReportedAsync(admin, reported))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await DecideAsync(admin, notReported, await NotReportedAsync(admin, notReported))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{reported}");
        item.GetProperty("status").GetString().ShouldBe("Reported");
        var decision = item.GetProperty("decision");
        decision.GetProperty("reportedOn").GetString().ShouldBe(Today);
        decision.GetProperty("reference").GetString().ShouldBe("SAMPLE-2027-0001");
        decision.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        decision.GetProperty("by").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
        var other = (await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{notReported}")).GetProperty("decision");
        other.GetProperty("note").GetString().ShouldBe("No reasonable grounds once the sale agreement arrived.");
        other.GetProperty("reportedOn").ValueKind.ShouldBe(JsonValueKind.Null);
        other.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
        (await MonitoringHttp.IdsAsync(admin, "/suspicion-records?status=Reported")).ShouldBe([reported]);
        (await MonitoringHttp.IdsAsync(admin, "/suspicion-records?status=Open")).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(admin, "/suspicion-records?status=NotReported,Reported")).ShouldBe([notReported, reported]);
    }

    [Test]
    public async Task EachRefusalOfADecision_IsAtItsField_AndTheRecordStaysOpen()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await OpenedAsync(admin, world.Customer.PublicId);
        var before = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");

        var cases = new (object Body, string Field)[]
        {
            (await ReportedAsync(admin, id, reportedOn: before), "ReportedOn"),
            (await ReportedAsync(admin, id, reference: null), "Reference"),
            (await ReportedAsync(admin, id, reference: new string('R', 101)), "Reference"),
            (await NotReportedAsync(admin, id, note: null), "Note"),
            (await NotReportedAsync(admin, id, reportedOn: Today), "ReportedOn"),
            (await NotReportedAsync(admin, id, reference: "SAMPLE"), "Reference"),
            (await NotReportedAsync(admin, id, note: new string('n', 4001)), "Note"),
            (new { decision = "Maybe", rowVersion = await RowVersionAsync(admin, id) }, "Decision"),
            (new { decision = "Reported", reportedOn = Today, reference = "R" }, "RowVersion")
        };
        foreach (var (body, field) in cases)
        {
            (await MonitoringHttp.ErrorsAsync(await DecideAsync(admin, id, body), field)).Length.ShouldBe(1, field);
        }

        var noDay = await DecideAsync(admin, id, new { decision = "Reported", reference = "R", rowVersion = await RowVersionAsync(admin, id) });
        (await MonitoringHttp.ErrorsAsync(noDay, "ReportedOn")).Length.ShouldBe(1);
        (await MonitoringHttp.GetAsync(admin, $"/suspicion-records/{id}")).GetProperty("status").GetString().ShouldBe("Open");
    }

    [Test]
    public async Task AStaleRowVersion_Is409_AndADecidedRecord_CannotBeDecided()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var id = await OpenedAsync(admin, world.Customer.PublicId);

        var stale = await DecideAsync(admin, id, new { decision = "Reported", reportedOn = Today, reference = "R", rowVersion = "AAAAAAAAAAE=" });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await MonitoringHttp.JsonAsync(stale, HttpStatusCode.Conflict)).GetProperty("code").GetString().ShouldBe("stale_row_version");

        (await DecideAsync(admin, id, await NotReportedAsync(admin, id))).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await MonitoringHttp.ErrorsAsync(await DecideAsync(admin, id, await ReportedAsync(admin, id)), "Status"))
            .ShouldBe(["The suspicion record is NotReported and cannot be decided."]);
    }

    [Test]
    public async Task AnUnknownStatusInTheFilter_IsRefused()
    {
        var world = await NominatedWorld.CreateAsync();

        (await MonitoringHttp.ErrorsAsync(await MonitoringHttp.Send(HttpMethod.Get, "/suspicion-records?status=Suspected", world.TenantAdmin.AccessToken), "Status"))
            .ShouldBe(["Status must name one or more of Open, Reported and NotReported, comma-separated."]);
    }

    [Test]
    public async Task AnAdviser_ASystemAdminAndACustomer_Get403OnEveryRoute_AndNoBearerIs401()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await OpenedAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { world.AdviserToken.AccessToken, system, world.CustomerToken.AccessToken })
        {
            (await MonitoringHttp.Send(HttpMethod.Get, "/suspicion-records", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await MonitoringHttp.Send(HttpMethod.Get, $"/suspicion-records/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await OpenAsync(token, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await DecideAsync(token, id, new { decision = "NotReported", note = "N", rowVersion = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await MonitoringHttp.Send(HttpMethod.Get, "/suspicion-records", null);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/suspicion-records")).ShouldBe([id]);
    }

    [Test]
    public async Task ARecordOrACustomerOfAnotherTenant_AndAnUnknownId_Are404()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var id = await OpenedAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId);
        var southAdmin = south.TenantAdmin.AccessToken;

        (await MonitoringHttp.Send(HttpMethod.Get, $"/suspicion-records/{id}", southAdmin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DecideAsync(southAdmin, id, new { decision = "NotReported", note = "N", rowVersion = "x" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await OpenAsync(southAdmin, north.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.Send(HttpMethod.Get, $"/suspicion-records/{Guid.NewGuid()}", southAdmin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await MonitoringHttp.IdsAsync(southAdmin, "/suspicion-records")).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(north.TenantAdmin.AccessToken, "/suspicion-records")).ShouldBe([id]);
    }

    [Test]
    public async Task OpeningAndDecidingARecord_ChangesNothingAnAdviserReadsOfTheCustomer()
    {
        var world = await NominatedWorld.CreateAsync();
        var adviser = world.AdviserToken.AccessToken;
        var admin = world.TenantAdmin.AccessToken;
        var customer = world.Customer.PublicId;
        var alert = await MonitoringHttp.RaisedAsync(adviser, customer);
        string[] reads = [$"/users/customers/{customer}", $"/users/customers/{customer}/due-diligence", "/users/customers"];
        var before = new List<string>();
        foreach (var path in reads)
        {
            before.Add(JsonSerializer.Serialize(await MonitoringHttp.GetAsync(adviser, path)));
        }

        var id = await OpenedAsync(admin, customer, alert);
        (await DecideAsync(admin, id, await ReportedAsync(admin, id))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        for (var index = 0; index < reads.Length; index++)
        {
            JsonSerializer.Serialize(await MonitoringHttp.GetAsync(adviser, reads[index])).ShouldBe(before[index], reads[index]);
        }

        (await MonitoringHttp.GetAsync(admin, $"/monitoring-alerts/{alert}")).GetProperty("status").GetString().ShouldBe("Open");
    }
}
