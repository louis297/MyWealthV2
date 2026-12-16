using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

/// <summary>Compliance-role §9.1: an officer of a Tenant made through the people routes, signed in on adviser-portal.</summary>
internal static class ComplianceFixture
{
    public const string Password = "Passw0rd!";

    /// <summary>Creates a ComplianceOfficer of <paramref name="tenant"/> as the SystemAdmin and signs the person in on the
    /// Adviser Portal with the firm's code. Returns the person's id and access token.</summary>
    public static async Task<(Guid Id, string Token)> OfficerAsync(
        Tenant tenant, string name = "Morgan Reid", string? email = null)
    {
        email ??= $"officer-{Guid.NewGuid():N}@{tenant.Code}.example";
        var admin = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var id = await ComplianceOfficerTests.CreateAsync(admin, tenant.PublicId, name, email);
        var tokens = await FunctionalTestSetup.Oidc.SignInAsync(email, Password, tenant.Code);
        return (id, tokens.AccessToken);
    }
}
