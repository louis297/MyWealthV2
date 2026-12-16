using System.Net;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;

namespace MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

/// <summary>Compliance-role R29: no log line holds the name, the email address, the password or the search text of the
/// people routes of a compliance officer.</summary>
[Parallelizable]
public class ComplianceOfficerLogTests : TestBase
{
    private const string Name = "Quinlan Zebedee-Marsh";
    private const string Renamed = "Quinlan Zebedee-Ashworth";
    private const string Email = "quinlan.zebedee@north.example";
    private const string Password = "Wombat-Glacier-91";
    private const string Search = "zebedee-search-text";

    private static CapturedWebApiLogs Logs() => FunctionalTestSetup.WebApiServices.GetRequiredService<CapturedWebApiLogs>();

    [Test]
    public async Task ACreate_AnUpdate_AndAListWithASearch_LogNoValue()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        Logs().Clear();

        var created = await TenantAdminHttp.Send(HttpMethod.Post, "/users/compliance-officers", token,
            new { tenantId = tenant.PublicId, name = Name, email = Email, password = Password });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var refused = await TenantAdminHttp.Send(HttpMethod.Post, "/users/compliance-officers", token,
            new { tenantId = tenant.PublicId, name = Name, email = Email, password = Password });
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var id = (await System.Text.Json.JsonDocument.ParseAsync(await created.Content.ReadAsStreamAsync()))
            .RootElement.GetProperty("id").GetGuid();
        (await TenantAdminHttp.Send(HttpMethod.Put, $"/users/compliance-officers/{id}", token,
            new { name = Renamed, rowVersion = await ComplianceOfficerTests.RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantAdminHttp.Send(HttpMethod.Get, $"/users/compliance-officers?search={Search}", token))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var lines = Logs().Lines;
        lines.ShouldNotBeEmpty();
        foreach (var value in new[] { Name, Renamed, Email, Password, Search, "Zebedee" })
        {
            lines.ShouldAllBe(line => !line.Contains(value, StringComparison.OrdinalIgnoreCase), value);
        }
    }
}
