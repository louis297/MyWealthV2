using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Tenants;

/// <summary>Compliance-role R14, R16: <c>compliance</c> on the tenant routes, and the guard of reserving.</summary>
[Parallelizable]
public class TenantComplianceTests : TestBase
{
    private const string ShapeMessage = "Compliance must give reserved as true or false.";

    private const string GuardMessage = "Compliance can be reserved once the tenant has an active compliance officer.";

    private static object CreateBody(string code, object? compliance) => new
    {
        name = "Firm " + code,
        code,
        reportingCurrency = "NZD",
        allowedCustodyModes = new[] { "External", "Custodial" },
        compliance
    };

    private static async Task<JsonElement> GetAsync(string accessToken, string path)
    {
        var response = await TenantHttp.Send(HttpMethod.Get, path, accessToken);
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateAsync(string accessToken, string code, object? compliance)
    {
        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", accessToken, CreateBody(code, compliance));
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.Created, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetGuid();
    }

    internal static async Task<HttpResponseMessage> UpdateAsync(string accessToken, Guid id, object? compliance)
    {
        var item = await GetAsync(accessToken, $"/tenants/{id}");
        return await TenantHttp.Send(HttpMethod.Put, $"/tenants/{id}", accessToken, new
        {
            name = item.GetProperty("name").GetString(),
            compliance,
            rowVersion = item.GetProperty("rowVersion").GetString()
        });
    }

    private static string? ComplianceOf(JsonElement item) =>
        item.TryGetProperty("compliance", out var compliance) ? JsonSerializer.Serialize(compliance) : null;

    private static async Task<string[]> ErrorsAsync(HttpResponseMessage response)
    {
        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, content);
        using var json = JsonDocument.Parse(content);
        return json.RootElement.TryGetProperty("errors", out var errors) && errors.TryGetProperty("Compliance", out var messages)
            ? messages.EnumerateArray().Select(message => message.GetString()!).ToArray()
            : [];
    }

    [Test]
    public async Task Create_WithoutTheFieldOrWithFalse_DoesNotReserve_OnEveryRead()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var id = await CreateAsync(system, "compliance-default", null);
        await CreateAsync(system, "compliance-false", new { reserved = false });

        ComplianceOf(await GetAsync(system, $"/tenants/{id}")).ShouldBe("""{"reserved":false}""");
        ComplianceOf(await GetAsync(system, "/tenants/by-code/compliance-default")).ShouldBe("""{"reserved":false}""");
        ComplianceOf((await GetAsync(system, "/tenants?search=compliance-default")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == id)).ShouldBe("""{"reserved":false}""");
        ComplianceOf(await GetAsync(system, "/tenants/by-code/compliance-false")).ShouldBe("""{"reserved":false}""");
    }

    [Test]
    public async Task Create_WithTrue_IsRefused_AsANewTenantHasNoOfficer()
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        var response = await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody("compliance-true", new { reserved = true }));

        (await ErrorsAsync(response)).ShouldBe([GuardMessage]);
    }

    [Test]
    public async Task Update_WithTrue_NeedsAnActiveOfficer_AndADisabledOneDoesNotCount()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;

        (await ErrorsAsync(await UpdateAsync(system, tenant.PublicId, new { reserved = true }))).ShouldBe([GuardMessage]);

        var officer = await TestApp.CreatePersonAsync(UserRole.ComplianceOfficer, "Morgan", "morgan@north", "Password1!", tenant.Id);
        await DisablePersonAsync(officer.Id);
        (await ErrorsAsync(await UpdateAsync(system, tenant.PublicId, new { reserved = true }))).ShouldBe([GuardMessage]);

        await ComplianceFixture.OfficerAsync(tenant);
        var taken = await UpdateAsync(system, tenant.PublicId, new { reserved = true });
        taken.StatusCode.ShouldBe(HttpStatusCode.NoContent, await taken.Content.ReadAsStringAsync());
        ComplianceOf(await GetAsync(system, $"/tenants/{tenant.PublicId}")).ShouldBe("""{"reserved":true}""");
    }

    [Test]
    public async Task Update_WithoutTheField_LeavesIt_AndFalseIsAlwaysTaken()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        await ComplianceFixture.OfficerAsync(tenant);
        (await UpdateAsync(system, tenant.PublicId, new { reserved = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await UpdateAsync(system, tenant.PublicId, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ComplianceOf(await GetAsync(system, $"/tenants/{tenant.PublicId}")).ShouldBe("""{"reserved":true}""");

        (await UpdateAsync(system, tenant.PublicId, new { reserved = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        ComplianceOf(await GetAsync(system, $"/tenants/{tenant.PublicId}")).ShouldBe("""{"reserved":false}""");
    }

    [Test]
    public async Task ATenantAdmin_ReadsTheSettingOnTheItemOfTheirTenant()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var admin = await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Taylor", "taylor@north", "Password1!", tenant.Id);

        ComplianceOf(await GetAsync((await TestApp.IssueAccessTokenAsync(admin)).AccessToken, "/tenants/by-code/north-advisory"))
            .ShouldBe("""{"reserved":false}""");
    }

    private static IEnumerable<TestCaseData> WrongShapes()
    {
        yield return new TestCaseData("no reserved", new { });
        yield return new TestCaseData("another member", new { reserved = false, other = 1 });
        yield return new TestCaseData("a text", new { reserved = "true" });
        yield return new TestCaseData("a number", new { reserved = 1 });
        yield return new TestCaseData("a null member", new { reserved = (bool?)null });
        yield return new TestCaseData("a boolean", true);
        yield return new TestCaseData("a list", new[] { true });
    }

    [TestCaseSource(nameof(WrongShapes))]
    public async Task AWrongShape_IsRefusedAtCompliance_OnCreateAndOnUpdate(string description, object compliance)
    {
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        var code = "compliance-shape-" + Guid.NewGuid().ToString("N")[..8];

        (await ErrorsAsync(await TenantHttp.Send(HttpMethod.Post, "/tenants", system, CreateBody(code, compliance))))
            .ShouldBe([ShapeMessage], description);

        var id = await CreateAsync(system, code, null);
        (await ErrorsAsync(await UpdateAsync(system, id, compliance))).ShouldBe([ShapeMessage], description);
    }

    [Test]
    public async Task AWriteOfTheSetting_WritesNoOutboxRow()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var system = (await TenantHttp.SignInSystemAdmin()).AccessToken;
        await ComplianceFixture.OfficerAsync(tenant);
        var before = await OutboxCountAsync();

        (await UpdateAsync(system, tenant.PublicId, new { reserved = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await UpdateAsync(system, tenant.PublicId, new { reserved = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await OutboxCountAsync()).ShouldBe(before);
    }

    private static async Task DisablePersonAsync(int personId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        (await db.DomainUsers.SingleAsync(row => row.Id == personId)).Disable();
        await db.SaveChangesAsync();
    }

    private static async Task<int> OutboxCountAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.OutboxMessages.IgnoreQueryFilters().CountAsync();
    }
}
