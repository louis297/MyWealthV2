using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AccountMonitoring;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Application.FunctionalTests.Withdrawals;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence;

/// <summary>Compliance-role R15, R17, R22: in a Tenant that reserves compliance a TenantAdmin holds none of the
/// compliance permissions and reads what an Adviser reads there; what was started goes on with the officers; back to
/// false gives it all back.</summary>
[Parallelizable]
public class ReservedComplianceTests : TestBase
{
    private static readonly string Today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");

    [Test]
    public async Task ATenantAdminOfAReservingTenant_Gets403OnARouteOfEachCompliancePermission()
    {
        var (world, _, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, customer);
        await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;

        await ComplianceFixture.ReserveAsync(world.Tenant);

        (await DecisionHttp.PostAsync(admin, customer, "approve", DecisionHttp.ApproveBody())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, ScreeningHttp.ScreeningPath(customer), admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, RestrictionHttp.Path(customer), admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/monitoring-alerts", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/suspicion-records", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, "/screening-hits", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await FileHttp.MakeAsync(admin, customer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, ReviewHttp.NoUpdatePath(customer), admin, new { reasons = new[] { Guid.NewGuid() }, note = "No." }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CurrentUserComplianceTests.CompliancePermissions(admin)).ShouldBe(false);
    }

    [Test]
    public async Task ATenantAdminOfAReservingTenant_ReadsWhatAnAdviserReads()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        await DueDiligenceFixture.ApproveAsync(customer);
        await ReviewDb.SetRatingMonthsAsync(world.Tenant.Id, "Low", 12);
        await ComplianceFixture.OfficerAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;

        await ComplianceFixture.ReserveAsync(world.Tenant);

        var record = await DueDiligenceHttp.GetAsync(admin, customer);
        record.GetProperty("approved").GetProperty("decision").TryGetProperty("riskRating", out _).ShouldBeFalse();
        record.GetProperty("screening").EnumerateObject().Select(property => property.Name)
            .ShouldBe(["state", "approvalWaits"], ignoreOrder: true);
        record.GetProperty("review").TryGetProperty("nextReviewOn", out _).ShouldBeFalse();
        (await Item($"/tenants/by-code/{world.Tenant.Code}", admin)).TryGetProperty("monitoring", out _).ShouldBeFalse();
    }

    [Test]
    public async Task ATenantAdminOfAReservingTenant_StillRunsTheFirm()
    {
        var world = await WithdrawalWorld.CreateAsync();
        await ComplianceFixture.OfficerAsync(world.Tenant);
        var withdrawal = await world.RequestAsync(100m);
        await ComplianceFixture.ReserveAsync(world.Tenant);
        var admin = world.TenantAdmin;
        var customer = world.People.OtherCustomer.PublicId;

        var party = await EvidenceHttp.RecordAsync(admin, customer);
        var passport = await EvidenceHttp.AddDocumentAsync(admin, customer, party);
        await EvidenceHttp.AddVerificationAsync(admin, customer, party, EvidenceHttp.InPerson(passport));
        await DecisionHttp.SubmitAsync(admin, customer);
        (await Send(HttpMethod.Post, "/users/customers", admin, new
        {
            name = "New One", email = "new@north.example", password = "Passw0rd!", adviserId = world.People.Adviser.PublicId
        })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var approve = await WithdrawalHttp.ActAsync(admin, withdrawal, "approve");
        approve.StatusCode.ShouldBe(HttpStatusCode.NoContent, await approve.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task WhatATenantAdminStartedBefore_GoesOnWithTheOfficers()
    {
        var (world, party, _) = await DecisionHttp.ReadyWorldAsync();
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        await DecisionHttp.SubmitAsync(admin, customer);
        await ScreeningHttp.OwnSearchAsync(admin, customer, party, [ScreeningHttp.Entry()]);
        var hit = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(admin, customer)).Single();
        await DecisionHttp.ShouldBeNoContent(await Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, hit.GetProperty("id").GetGuid(), "dismiss"),
            admin, new { note = "Born 1961; our customer 1990.", rowVersion = hit.GetProperty("rowVersion").GetString() }));
        var record = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin,
            new { customerId = customer, formedOn = Today, grounds = "A deposit far above the expected deposits." }));

        await ComplianceFixture.ReserveAsync(world.Tenant);

        var proposed = ScreeningHttp.Hits(await ScreeningHttp.GetScreeningAsync(officer, customer)).Single();
        await DecisionHttp.ShouldBeNoContent(await Send(HttpMethod.Post, ScreeningHttp.HitPath(customer, proposed.GetProperty("id").GetGuid(), "confirm"),
            officer, new { note = (string?)null, rowVersion = proposed.GetProperty("rowVersion").GetString() }));
        await DecisionHttp.ApproveAsync(officer, customer);
        (await Send(HttpMethod.Get, $"/suspicion-records/{record}", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, $"/suspicion-records/{record}", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task BackToFalse_ATenantAdminReadsItAllAgain()
    {
        var world = await NominatedWorld.CreateAsync();
        var customer = world.Customer.PublicId;
        await DueDiligenceFixture.ApproveAsync(customer);
        var admin = world.TenantAdmin.AccessToken;
        var record = await MonitoringHttp.IdAsync(await MonitoringHttp.Send(HttpMethod.Post, "/suspicion-records", admin,
            new { customerId = customer, formedOn = Today, grounds = "A deposit far above the expected deposits." }));
        await ComplianceFixture.OfficerAsync(world.Tenant);
        await ComplianceFixture.ReserveAsync(world.Tenant);
        (await Send(HttpMethod.Get, $"/suspicion-records/{record}", admin)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ComplianceFixture.ReserveAsync(world.Tenant, reserved: false);

        (await Send(HttpMethod.Get, $"/suspicion-records/{record}", admin)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await DueDiligenceHttp.GetAsync(admin, customer)).GetProperty("approved").GetProperty("decision")
            .TryGetProperty("riskRating", out _).ShouldBeTrue();
        (await CurrentUserComplianceTests.CompliancePermissions(admin)).ShouldBe(true);
    }

    private static Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, object? body = null) =>
        DueDiligenceHttp.Send(method, path, token, body);

    private static async Task<JsonElement> Item(string path, string token)
    {
        var response = await Send(HttpMethod.Get, path, token);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }
}
