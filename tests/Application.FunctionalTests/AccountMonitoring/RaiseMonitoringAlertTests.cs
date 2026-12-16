using System.Net;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;

namespace MyWealthV2.Application.FunctionalTests.AccountMonitoring;

/// <summary>Account-monitoring R1, R15: <c>POST /monitoring-alerts</c>, an alert a person raises by hand.</summary>
[Parallelizable]
public class RaiseMonitoringAlertTests : TestBase
{
    private const string NoteMessage = "Note is required and must be at most 2000 characters.";

    [Test]
    public async Task AnAdviser_RaisesOneForTheirCustomer_WhichATenantAdminReads_WithThePersonTheNoteAndTheAccount()
    {
        var world = await NominatedWorld.CreateAsync();
        var account = await AccountHttp.OpenAccountAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var id = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId,
            "  Asked on the phone how to pay in cash through a friend's account.  ", account);

        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{id}");
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(world.Customer.PublicId);
        item.GetProperty("customer").GetProperty("name").GetString().ShouldBe(world.Customer.Name);
        item.GetProperty("accountId").GetGuid().ShouldBe(account);
        item.GetProperty("rule").GetString().ShouldBe("RaisedByPerson");
        item.GetProperty("status").GetString().ShouldBe("Open");
        item.GetProperty("raisedBy").GetProperty("id").GetGuid().ShouldBe(world.Adviser.PublicId);
        item.GetProperty("raisedBy").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        item.GetProperty("note").GetString().ShouldBe("Asked on the phone how to pay in cash through a friend's account.");
        item.GetProperty("subject").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        item.GetProperty("band").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        item.GetProperty("detail").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        item.GetProperty("closed").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        item.GetProperty("reviewReason").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Test]
    public async Task ATenantAdmin_RaisesOneForAnyCustomerOfTheFirm_WithNoAccount()
    {
        var world = await NominatedWorld.CreateAsync();

        var id = await MonitoringHttp.RaisedAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        var item = await MonitoringHttp.GetAsync(world.TenantAdmin.AccessToken, $"/monitoring-alerts/{id}");
        item.GetProperty("customer").GetProperty("id").GetGuid().ShouldBe(world.OtherCustomer.PublicId);
        item.GetProperty("accountId").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
    }

    [Test]
    public async Task TheAdviser_CannotReadTheAlertTheyRaised()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);

        (await MonitoringHttp.Send(HttpMethod.Get, $"/monitoring-alerts/{id}", world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MonitoringHttp.Send(HttpMethod.Get, "/monitoring-alerts", world.AdviserToken.AccessToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task TwoAlertsWithTheSameNote_AreTwoAlerts()
    {
        var world = await NominatedWorld.CreateAsync();

        var first = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Same note.");
        var second = await MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Same note.");

        first.ShouldNotBe(second);
        (await MonitoringHttp.IdsAsync(world.TenantAdmin.AccessToken, "/monitoring-alerts")).ShouldBe([first, second]);
    }

    [Test]
    public async Task AnAccountOfAnotherCustomer_IsRefusedAtAccountId_AndNothingIsWritten()
    {
        var world = await NominatedWorld.CreateAsync();
        var otherAccount = await AccountHttp.OpenAccountAsync(world.TenantAdmin.AccessToken, world.OtherCustomer.PublicId);

        var response = await MonitoringHttp.RaiseAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, accountId: otherAccount);

        (await MonitoringHttp.ErrorsAsync(response, "AccountId")).ShouldBe(["AccountId must be an account of this customer."]);
        (await MonitoringHttp.AlertCountAsync()).ShouldBe(0);
    }

    [TestCase(null)]
    [TestCase("   ")]
    public async Task ANoteThatIsMissingOrBlank_IsRefusedAtNote(string? note)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await MonitoringHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, note);

        (await MonitoringHttp.ErrorsAsync(response, "Note")).ShouldBe([NoteMessage]);
    }

    [Test]
    public async Task ANoteOf2001Characters_IsRefusedAtNote()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await MonitoringHttp.RaiseAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, new string('x', 2001));

        (await MonitoringHttp.ErrorsAsync(response, "Note")).ShouldBe([NoteMessage]);
    }

    [Test]
    public async Task AFieldTheRuleDoesNotName_Is400()
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts", world.AdviserToken.AccessToken,
            new { customerId = world.Customer.PublicId, note = "A note.", rule = "PayerName" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await MonitoringHttp.AlertCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task AnotherAdvisersCustomer_ACustomerOfAnotherTenant_AnUnknownIdAndAPersonWhoIsNoCustomer_Are404_AndNothingIsWritten()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        foreach (var (token, customer) in new[]
                 {
                     (north.AdviserToken.AccessToken, north.OtherCustomer.PublicId),
                     (south.TenantAdmin.AccessToken, north.Customer.PublicId),
                     (south.AdviserToken.AccessToken, north.Customer.PublicId),
                     (north.TenantAdmin.AccessToken, Guid.NewGuid()),
                     (north.TenantAdmin.AccessToken, north.Adviser.PublicId)
                 })
        {
            (await MonitoringHttp.RaiseAsync(token, customer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await MonitoringHttp.AlertCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearerIs401WithoutRedirect()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = await TenantHttpSystemAdmin();

        (await MonitoringHttp.RaiseAsync(system, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await MonitoringHttp.RaiseAsync(world.CustomerToken.AccessToken, world.Customer.PublicId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var anonymous = await MonitoringHttp.Send(HttpMethod.Post, "/monitoring-alerts", null, new { customerId = world.Customer.PublicId, note = "A note." });
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        anonymous.Headers.Location.ShouldBeNull();
        (await MonitoringHttp.AlertCountAsync()).ShouldBe(0);
    }

    private static async Task<string> TenantHttpSystemAdmin() => (await Tenants.TenantHttp.SignInSystemAdmin()).AccessToken;
}
