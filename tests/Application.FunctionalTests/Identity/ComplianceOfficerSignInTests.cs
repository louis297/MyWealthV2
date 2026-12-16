using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;

namespace MyWealthV2.Application.FunctionalTests.Identity;

/// <summary>Compliance-role R4: a ComplianceOfficer signs in on adviser-portal with the firm's code and on no other
/// client; a disabled one completes no authorization.</summary>
public class ComplianceOfficerSignInTests : TestBase
{
    [Test]
    public async Task AnOfficer_SignsInOnTheAdviserPortal_AndReadsThemself()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");

        var (id, token) = await ComplianceFixture.OfficerAsync(tenant, email: "morgan@north.example");

        var me = await TenantAdminHttp.Send(HttpMethod.Get, "/users/me", token);
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("id").GetGuid().ShouldBe(id);
        json.RootElement.GetProperty("role").GetString().ShouldBe("complianceOfficer");
        json.RootElement.GetProperty("tenantCode").GetString().ShouldBe("north-advisory");
    }

    [Test]
    public async Task AnOfficer_OnTheBackOffice_GetsNoCode()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var admin = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        await ComplianceOfficerTests.CreateAsync(admin, tenant.PublicId, "Morgan Reid", "morgan@north.example");

        var login = await FunctionalTestSetup.BackOfficeOidc.SubmitLoginAsync(
            "morgan@north.example", ComplianceFixture.Password, "north-advisory");

        login.Code.ShouldBeNull();
    }

    [Test]
    public async Task ADisabledOfficer_GetsNoCode()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var admin = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var id = await ComplianceOfficerTests.CreateAsync(admin, tenant.PublicId, "Morgan Reid", "morgan@north.example");
        (await TenantAdminHttp.Send(HttpMethod.Post, $"/users/compliance-officers/{id}/disable", admin,
            new { rowVersion = await ComplianceOfficerTests.RowVersion(id, admin) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var login = await FunctionalTestSetup.Oidc.SubmitLoginAsync(
            "morgan@north.example", ComplianceFixture.Password, "north-advisory");

        login.Code.ShouldBeNull();
    }
}
