using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Customer-statement R30: <c>firmDetails</c> on the tenant routes.</summary>
[Parallelizable]
public class TenantFirmDetailsTests : TestBase
{
    private static object CreateBody(string code, object? firmDetails) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        firmDetails
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? firmDetails)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, firmDetails));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, object body) =>
        await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, body);

    private static async Task<string?> RowVersionAsync(string accessToken, Guid id) =>
        (await GetAsync(accessToken, $"/tenants/{id}")).GetProperty("rowVersion").GetString();

    private static (string?, string?, string?, string?) Details(JsonElement item)
    {
        var details = item.GetProperty("firmDetails");
        return (Text(details, "name"), Text(details, "address"), Text(details, "contact"), Text(details, "note"));
    }

    private static string? Text(JsonElement item, string name) =>
        item.GetProperty(name).ValueKind == JsonValueKind.Null ? null : item.GetProperty(name).GetString();

    [Test]
    public async Task Create_WithFirmDetails_StoresThemTrimmed_OnTheThreeReads()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "with-details", new
        {
            name = " Demo Wealth Limited ",
            address = "1 Example Street\nWellington 6011\nNew Zealand",
            contact = "Questions about this document: statements@demo.example",
            note = (string?)null
        });

        var expected = ("Demo Wealth Limited", "1 Example Street\nWellington 6011\nNew Zealand",
            "Questions about this document: statements@demo.example", (string?)null);
        Details(await GetAsync(system, $"/tenants/{id}")).ShouldBe(expected);
        Details(await GetAsync(system, "/tenants/by-code/with-details")).ShouldBe(expected);
        Details((await GetAsync(system, "/tenants?search=with-details")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe(expected);
    }

    [Test]
    public async Task Create_WithoutFirmDetails_HasNone()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "no-details", null);

        var item = await GetAsync(system, $"/tenants/{id}");
        item.GetProperty("firmDetails").EnumerateObject().Select(property => property.Name)
            .ShouldBe(["name", "address", "contact", "note"]);
        Details(item).ShouldBe((null, null, null, null));
    }

    [Test]
    public async Task Update_WithoutFirmDetails_OrWithNull_LeavesThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "keep-details", new { name = "Keep", address = "1 Street", contact = "Ask", note = "FSP1" });

        var omitted = await UpdateAsync(system, id, new { name = "Firm keep-details Ltd", rowVersion = await RowVersionAsync(system, id) });
        omitted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await omitted.Content.ReadAsStringAsync());
        var sentNull = await UpdateAsync(system, id, new
        {
            name = "Firm keep-details Ltd", firmDetails = (object?)null, rowVersion = await RowVersionAsync(system, id)
        });
        sentNull.StatusCode.ShouldBe(HttpStatusCode.NoContent, await sentNull.Content.ReadAsStringAsync());

        Details(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("Keep", "1 Street", "Ask", "FSP1"));
    }

    [Test]
    public async Task Update_WithFirmDetails_ReplacesAllFour_AndABlankOrMissingMemberClearsIt()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "replace-details", new { name = "Old", address = "1 Street", contact = "Ask", note = "FSP1" });

        var response = await UpdateAsync(system, id, new
        {
            name = "Firm replace-details",
            firmDetails = new { name = "  ", contact = "Write to us" },
            rowVersion = await RowVersionAsync(system, id)
        });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        Details(await GetAsync(system, $"/tenants/{id}")).ShouldBe(((string?)null, (string?)null, "Write to us", (string?)null));
    }

    private static IEnumerable<TestCaseData> Refused()
    {
        yield return new TestCaseData(new { name = new string('n', 201) }, "name must be at most 200 characters.").SetArgDisplayNames("A name of 201");
        yield return new TestCaseData(new { address = new string('a', 401) }, "address must be at most 400 characters.").SetArgDisplayNames("An address of 401");
        yield return new TestCaseData(new { address = "1\n2\n3\n4\n5" }, "address must have at most 4 lines.").SetArgDisplayNames("An address of 5 lines");
        yield return new TestCaseData(new { contact = "one\ntwo" }, "contact must be one line.").SetArgDisplayNames("A contact of 2 lines");
        yield return new TestCaseData(new { note = new string('x', 201) }, "note must be at most 200 characters.").SetArgDisplayNames("A note of 201");
    }

    [TestCaseSource(nameof(Refused))]
    public async Task Create_WithFirmDetailsThatCannotBeStored_Returns400_UnderFirmDetails(object firmDetails, string message)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody("bad-details", firmDetails));

        (await CustodialHttp.ErrorsAsync(response))["FirmDetails"].ShouldBe([message]);
        (await TenantHttp.Send(HttpMethod.Get, "/tenants/by-code/bad-details", system)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCaseSource(nameof(Refused))]
    public async Task Update_WithFirmDetailsThatCannotBeStored_Returns400_UnderFirmDetails_AndChangesNothing(object firmDetails, string message)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "update-bad", new { name = "Kept" });

        var response = await UpdateAsync(system, id, new
        {
            name = "Firm update-bad", firmDetails, rowVersion = await RowVersionAsync(system, id)
        });

        (await CustodialHttp.ErrorsAsync(response))["FirmDetails"].ShouldBe([message]);
        Details(await GetAsync(system, $"/tenants/{id}")).ShouldBe(("Kept", (string?)null, (string?)null, (string?)null));
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheFirmDetailsByCode_AndCannotWriteThem()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(system, "admin-reads", new { name = "Admin Reads Limited", contact = "Ask us" });
        int tenantId;
        await using (var scope = FunctionalTestSetup.WebApiServices.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            tenantId = await db.Tenants.IgnoreQueryFilters().Where(row => row.PublicId == id).Select(row => row.Id).SingleAsync();
        }

        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Tess", "tess@admin-reads", "Password1!", tenantId);
        var admin = (await FunctionalTestSetup.Oidc.SignInAsync("tess@admin-reads", "Password1!", "admin-reads")).AccessToken;

        Details(await GetAsync(admin, "/tenants/by-code/admin-reads")).ShouldBe(("Admin Reads Limited", (string?)null, "Ask us", (string?)null));
        var write = await UpdateAsync(admin, id, new
        {
            name = "Firm admin-reads", firmDetails = new { name = "Changed" }, rowVersion = "x"
        });
        write.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
