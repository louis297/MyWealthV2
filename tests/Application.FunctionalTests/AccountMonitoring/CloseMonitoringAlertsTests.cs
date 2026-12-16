using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R21 to R24, R36: <c>POST /monitoring-alerts/close</c>, and the review reason of an alert
/// that is not explained.</summary>
[Parallelizable]
public class CloseMonitoringAlertsTests : TestBase
{
    private const string AlertsMessage = "Alerts must name open alerts of one customer.";

    private static Task<HttpResponseMessage> CloseAsync(string token, IEnumerable<Guid> alerts, string outcome = "Explained", string? note = "Payer is the customer's partner.") =>
        MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts/close", token, new { alerts = alerts.ToArray(), outcome, note });

    private static async Task ClosedAsync(string token, IEnumerable<Guid> alerts, string outcome = "Explained")
    {
        var response = await CloseAsync(token, alerts, outcome);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static string ReviewPath(Guid customer) => $"/users/customers/{customer}/due-diligence";

    private static async Task<int> ReasonCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DueDiligenceReviewReasons.IgnoreQueryFilters().CountAsync();
    }

    [Test]
    public async Task OneAlert_ClosedAsExplained_KeepsTheOutcomeThePersonTheTimeAndTheNote_AndRaisesNoReason()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await ClosedAsync(world.TenantAdmin.AccessToken, [alert]);

        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{alert}");
        item.GetProperty("status").GetString().ShouldBe("Closed");
        var closed = item.GetProperty("closed");
        closed.GetProperty("outcome").GetString().ShouldBe("Explained");
        closed.GetProperty("by").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
        closed.GetProperty("at").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        closed.GetProperty("note").GetString().ShouldBe("Payer is the customer's partner.");
        item.GetProperty("reviewReason").ValueKind.ShouldBe(JsonValueKind.Null);
        (await ReasonCountAsync()).ShouldBe(0);
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts?status=Closed")).ShouldBe([alert]);
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts?status=Open")).ShouldBeEmpty();
    }

    [Test]
    public async Task SeveralAlertsOfOneCustomer_ClosedAsUnexplained_RaiseOneReasonEach_WhichOnlyAReaderOfAlertsReads()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var first = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, customer);
        var second = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, customer);
        var admin = world.TenantAdmin.AccessToken;
        var adviser = world.AdviserToken.AccessToken;

        await ClosedAsync(admin, [first, second], "Unexplained");

        var reasons = (await MonitoringHttp.GetAsync(admin, $"{ReviewPath(customer)}/review/reasons")).GetProperty("items")
            .EnumerateArray().ToList();
        reasons.Count.ShouldBe(2);
        reasons.ShouldAllBe(reason => reason.GetProperty("kind").GetString() == "MonitoringAlert");
        reasons.Select(reason => reason.GetProperty("detail").GetProperty("alert").GetGuid()).ShouldBe([first, second], ignoreOrder: true);
        reasons.ShouldAllBe(reason => reason.GetProperty("detail").GetProperty("rule").GetString() == "RaisedByPerson");
        reasons.ShouldAllBe(reason => reason.GetProperty("raisedBy").ValueKind == JsonValueKind.Null);
        var reasonOfFirst = (await MonitoringHttp.GetAsync(admin, $"/monitoring-alerts/{first}")).GetProperty("reviewReason").GetGuid();
        reasons.Select(reason => reason.GetProperty("id").GetGuid()).ShouldContain(reasonOfFirst);

        var staffRead = (await MonitoringHttp.GetAsync(admin, ReviewPath(customer))).GetProperty("review");
        staffRead.GetProperty("due").GetBoolean().ShouldBeTrue();
        staffRead.GetProperty("reasons").EnumerateArray().Select(kind => kind.GetString()).ShouldBe(["MonitoringAlert"]);
        var adviserRead = (await MonitoringHttp.GetAsync(adviser, ReviewPath(customer))).GetProperty("review");
        adviserRead.GetProperty("due").GetBoolean().ShouldBeTrue();
        adviserRead.GetProperty("reasons").EnumerateArray().ShouldBeEmpty();
        (await MonitoringHttp.GetAsync(adviser, $"{ReviewPath(customer)}/review/reasons")).GetProperty("items").EnumerateArray().ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(adviser, "/review-reasons?kind=MonitoringAlert")).ShouldBeEmpty();
        (await MonitoringHttp.IdsAsync(admin, "/review-reasons?kind=MonitoringAlert")).Length.ShouldBe(2);
    }

    [Test]
    public async Task Unexplained_OnACustomerWithNoApprovedRecord_ClosesTheAlert_AndRaisesNoReason()
    {
        var world = await NominatedWorld.CreateAsync();
        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        await ClosedAsync(world.TenantAdmin.AccessToken, [alert], "Unexplained");

        (await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{alert}")).GetProperty("status").GetString()
            .ShouldBe("Closed");
        (await ReasonCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task ANoUpdateDecision_ClosesTheReasonOfAnAlert_ForATenantAdmin()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, customer);
        await ClosedAsync(world.TenantAdmin.AccessToken, [alert], "Unexplained");
        var reason = (await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{alert}")).GetProperty("reviewReason").GetGuid();

        var response = await MonitoringHttp.Send(HttpMethod.Post, $"{ReviewPath(customer)}/review/no-update",
            world.SecondTenantAdmin.AccessToken, new { reasons = new[] { reason }, note = "The house sale is on file now." });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, ReviewPath(customer))).GetProperty("review").GetProperty("due")
            .GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task TheApprovalOfANewSubmission_ClosesTheReasonOfAnAlert()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        var customer = world.Customer.PublicId;
        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, customer);
        await ClosedAsync(world.TenantAdmin.AccessToken, [alert], "Unexplained");

        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, customer);
        await DueDiligenceHttp.SaveAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, customer);

        var reason = (await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"{ReviewPath(customer)}/review/reasons"))
            .GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        reason.GetProperty("status").GetString().ShouldBe("Closed");
        reason.GetProperty("closed").GetProperty("how").GetString().ShouldBe("Approval");
    }

    [Test]
    public async Task AlertsOfTwoCustomers_AClosedOne_ARepeat_AnUnknownId_AndAnAlertOfAnotherTenant_AreRefused_AndNothingIsWritten()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var admin = north.TenantAdmin.AccessToken;
        var ned = await MonitoringHttp.RaisedAsync(admin, north.Customer.PublicId);
        var olga = await MonitoringHttp.RaisedAsync(admin, north.OtherCustomer.PublicId);
        var closed = await MonitoringHttp.RaisedAsync(admin, north.Customer.PublicId);
        await ClosedAsync(admin, [closed]);
        var southern = await MonitoringHttp.RaisedAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId);

        foreach (var alerts in new[] { new[] { ned, olga }, [ned, closed], [ned, ned], [ned, Guid.NewGuid()], [southern], [ned, southern], [] })
        {
            (await MonitoringHttp.ErrorsAsync(await CloseAsync(admin, alerts), "Alerts")).ShouldBe([AlertsMessage]);
        }

        (await MonitoringHttp.IdsAsync(admin, "/monitoring-alerts?status=Open")).ShouldBe([ned, olga]);
        (await MonitoringHttp.IdsAsync(south.TenantAdmin.AccessToken, "/monitoring-alerts?status=Open")).ShouldBe([southern]);
    }

    [Test]
    public async Task TheSameCloseTwice_IsRefusedTheSecondTime()
    {
        var world = await NominatedWorld.CreateAsync();
        var alert = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);
        await ClosedAsync(world.TenantAdmin.AccessToken, [alert]);

        (await MonitoringHttp.ErrorsAsync(await CloseAsync(world.TenantAdmin.AccessToken, [alert]), "Alerts")).ShouldBe([AlertsMessage]);
    }

    [Test]
    public async Task AnOutcomeOrANoteThatIsWrong_IsRefusedAtItsField()
    {
        var world = await NominatedWorld.CreateAsync();
        var alert = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        (await MonitoringHttp.ErrorsAsync(await CloseAsync(world.TenantAdmin.AccessToken, [alert], "Suspicious"), "Outcome"))
            .ShouldBe(["Outcome must be Explained or Unexplained."]);
        (await MonitoringHttp.ErrorsAsync(await CloseAsync(world.TenantAdmin.AccessToken, [alert], note: " "), "Note"))
            .ShouldBe(["Note is required and must be at most 2000 characters."]);
        var extra = await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts/close", world.TenantAdmin.AccessToken,
            new { alerts = new[] { alert }, outcome = "Explained", note = "Seen.", suspicion = true });
        extra.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts?status=Open")).ShouldBe([alert]);
    }

    [Test]
    public async Task AnAdviser_ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await NominatedWorld.CreateAsync();
        var alert = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        var system = (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { world.AdviserToken.AccessToken, system, world.CustomerToken.AccessToken })
        {
            (await CloseAsync(token, [alert])).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var anonymous = await CloseAsync(null!, [alert]);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts?status=Open")).ShouldBe([alert]);
    }
}
