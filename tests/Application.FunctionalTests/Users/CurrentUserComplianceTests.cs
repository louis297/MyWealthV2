using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.Users;

/// <summary>Compliance-role R22: <c>compliancePermissions</c> on <c>GET /users/me</c> for the roles of adviser-portal, and
/// no such field for a SystemAdmin and a Customer.</summary>
[Parallelizable]
public class CurrentUserComplianceTests : TestBase
{
    [Test]
    public async Task TheRolesOfTheAdviserPortal_ReadWhetherTheyHoldTheSet()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var admin = await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Taylor", "taylor@north", "Password1!", tenant.Id);
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@north", "Password1!", tenant.Id);
        var (_, officer) = await ComplianceFixture.OfficerAsync(tenant);

        (await CompliancePermissions((await TestApp.IssueAccessTokenAsync(admin)).AccessToken)).ShouldBe(true);
        (await CompliancePermissions((await TestApp.IssueAccessTokenAsync(adviser)).AccessToken)).ShouldBe(false);
        (await CompliancePermissions(officer)).ShouldBe(true);
    }

    [Test]
    public async Task ASystemAdminAndACustomer_GetNoSuchField()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@north", "Password1!", tenant.Id);
        var customer = await TestApp.CreatePersonAsync(
            UserRole.Customer, "Dee", "dee@north", "Password1!", tenant.Id, adviser.Id);

        (await CompliancePermissions((await TenantAdminHttp.SignInSystemAdmin()).AccessToken)).ShouldBeNull();
        (await CompliancePermissions((await TestApp.IssueAccessTokenAsync(customer)).AccessToken)).ShouldBeNull();
    }

    /// <summary><c>compliancePermissions</c> of the caller, or null when the read has no such field.</summary>
    internal static async Task<bool?> CompliancePermissions(string token)
    {
        var response = await TenantAdminHttp.Send(HttpMethod.Get, "/users/me", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("compliancePermissions", out var value) ? value.GetBoolean() : null;
    }
}
