using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

/// <summary>Compliance-role R1, R5, R6: the six routes of <c>/users/compliance-officers</c>, a SystemAdmin's only.</summary>
[Parallelizable]
public class ComplianceOfficerTests : TestBase
{
    private const string Path = "/users/compliance-officers";

    [Test]
    public async Task WithoutBearer_Returns401WithoutRedirect()
    {
        var response = await TenantAdminHttp.Send(HttpMethod.Get, Path, accessToken: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.Location.ShouldBeNull();
    }

    [TestCase(UserRole.TenantAdmin)]
    [TestCase(UserRole.Adviser)]
    [TestCase(UserRole.ComplianceOfficer)]
    [TestCase(UserRole.Customer)]
    public async Task EveryRoleButTheSystemAdmin_Gets403OnTheSixRoutes(UserRole role)
    {
        var tenant = await TestApp.CreateTenantAsync("Firm R", "firm-r");
        var adviser = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "ann@firm-r", "Password1!", tenant.Id);
        var person = role switch
        {
            UserRole.Adviser => adviser,
            UserRole.Customer => await TestApp.CreatePersonAsync(
                UserRole.Customer, "Dee", "dee@firm-r", "Password1!", tenant.Id, adviser.Id),
            _ => await TestApp.CreatePersonAsync(role, "Pat", "pat@firm-r", "Password1!", tenant.Id)
        };
        var token = (await TestApp.IssueAccessTokenAsync(person)).AccessToken;
        var id = Guid.NewGuid();

        (await TenantAdminHttp.Send(HttpMethod.Get, Path, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantAdminHttp.Send(HttpMethod.Get, $"{Path}/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(tenant.PublicId)))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantAdminHttp.Send(HttpMethod.Put, $"{Path}/{id}", token, new { name = "X", rowVersion = "AA==" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = "AA==" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/enable", token, new { rowVersion = "AA==" }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task SystemAdmin_CreatesAnActiveOfficer_AndReadsIt()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        var response = await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(tenant.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        created.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(["id"]);
        var id = created.RootElement.GetProperty("id").GetGuid();

        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await db.DomainUsers.SingleAsync(row => row.PublicId == id);
        person.Role.ShouldBe(UserRole.ComplianceOfficer);
        person.TenantId.ShouldBe(tenant.Id);
        person.AdviserId.ShouldBeNull();
        person.Status.ShouldBe(UserStatus.Active);
        (await db.Users.SingleAsync(user => user.Id == person.IdentityUserId)).TenantId.ShouldBe(tenant.Id);

        using var item = await ReadItem(id, token);
        item.RootElement.EnumerateObject().Select(property => property.Name).ShouldBe(
            ["id", "tenantId", "name", "email", "status", "isActive", "rowVersion", "created"], ignoreOrder: true);
        item.RootElement.GetProperty("tenantId").GetGuid().ShouldBe(tenant.PublicId);
        item.RootElement.GetProperty("name").GetString().ShouldBe("Morgan Reid");
        item.RootElement.GetProperty("email").GetString().ShouldBe("morgan@north.example");
        item.RootElement.GetProperty("status").GetString().ShouldBe("active");
        item.RootElement.GetProperty("isActive").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task TheEmailOfAnotherRoleInTheTenant_Returns400AtEmail()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        await TestApp.CreatePersonAsync(UserRole.Adviser, "Ann", "morgan@north.example", "Password1!", tenant.Id);
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        var response = await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(tenant.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").TryGetProperty("Email", out _).ShouldBeTrue();
    }

    [Test]
    public async Task ACreateWithAFieldOfAWrongShape_Returns400AtItsField()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        var response = await TenantAdminHttp.Send(HttpMethod.Post, Path, token, new
        {
            tenantId = tenant.PublicId,
            name = "",
            email = "not-an-email",
            password = "short"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        errors.TryGetProperty("Name", out _).ShouldBeTrue();
        errors.TryGetProperty("Email", out _).ShouldBeTrue();
        errors.TryGetProperty("Password", out _).ShouldBeTrue();
    }

    [Test]
    public async Task AnUnknownTenant_Returns404_AndADisabledOne400Disabled()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Tenants.SingleAsync(row => row.Id == tenant.Id)).Disable();
            await db.SaveChangesAsync();
        }

        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        (await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(Guid.NewGuid())))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var disabled = await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(tenant.PublicId));
        disabled.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await disabled.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("code").GetString().ShouldBe("disabled");
        json.RootElement.GetProperty("target").GetString().ShouldBe("tenant");
    }

    [Test]
    public async Task TheList_HoldsOfficersOnly_WithEachFilter()
    {
        var north = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var south = await TestApp.CreateTenantAsync("South Co", "south-co");
        await TestApp.CreatePersonAsync(UserRole.TenantAdmin, "Taylor", "taylor@north.example", "Password1!", north.Id);
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var morgan = await CreateAsync(token, north.PublicId, "Morgan Reid", "morgan@north.example");
        var sam = await CreateAsync(token, north.PublicId, "Sam Okafor", "sam@north.example");
        await CreateAsync(token, south.PublicId, "Riley South", "riley@south.example");
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{sam}/disable", token,
            new { rowVersion = await RowVersion(sam, token) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await Names($"{Path}", token)).ShouldBe(["Morgan Reid", "Riley South", "Sam Okafor"]);
        (await Names($"{Path}?tenantId={north.PublicId}", token)).ShouldBe(["Morgan Reid", "Sam Okafor"]);
        (await Names($"{Path}?tenantId={north.PublicId}&enabledOnly=true", token)).ShouldBe(["Morgan Reid"]);
        (await Names($"{Path}?search=okafor", token)).ShouldBe(["Sam Okafor"]);
        (await Names($"{Path}?search={morgan}", token)).ShouldBe(["Morgan Reid"]);
        (await Names($"{Path}?page=2&pageSize=2", token)).ShouldBe(["Sam Okafor"]);
        (await TenantAdminHttp.Send(HttpMethod.Get, $"{Path}?pageSize=101", token))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task TheIdOfAPersonOfAnotherRole_AndAnUnknownId_Return404()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var admin = await TestApp.CreatePersonAsync(
            UserRole.TenantAdmin, "Taylor", "taylor@north.example", "Password1!", tenant.Id);
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        foreach (var id in new[] { admin.PublicId, Guid.NewGuid() })
        {
            (await TenantAdminHttp.Send(HttpMethod.Get, $"{Path}/{id}", token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantAdminHttp.Send(HttpMethod.Put, $"{Path}/{id}", token, new { name = "X", rowVersion = "AA==" }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = "AA==" }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/enable", token, new { rowVersion = "AA==" }))
                .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task Update_ChangesTheNameOnly_WithTheRowVersion()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(token, tenant.PublicId, "Morgan Reid", "morgan@north.example");
        var rowVersion = await RowVersion(id, token);

        (await TenantAdminHttp.Send(HttpMethod.Put, $"{Path}/{id}", token, new { name = "Morgan R", rowVersion, email = "x@y.z" }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await TenantAdminHttp.Send(HttpMethod.Put, $"{Path}/{id}", token, new { name = "Morgan R", rowVersion = "AAAAAAAAAAA=" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TenantAdminHttp.Send(HttpMethod.Put, $"{Path}/{id}", token, new { name = "Morgan R", rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var item = await ReadItem(id, token);
        item.RootElement.GetProperty("name").GetString().ShouldBe("Morgan R");
        item.RootElement.GetProperty("email").GetString().ShouldBe("morgan@north.example");
    }

    [Test]
    public async Task DisableAndEnable_AreIdempotent_AndAStaleRowVersionReturns409()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(token, tenant.PublicId, "Morgan Reid", "morgan@north.example");

        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = "AAAAAAAAAAA=" }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = await RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = await RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using (var disabled = await ReadItem(id, token))
        {
            disabled.RootElement.GetProperty("status").GetString().ShouldBe("disabled");
            disabled.RootElement.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        }

        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/enable", token, new { rowVersion = await RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/enable", token, new { rowVersion = await RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var enabled = await ReadItem(id, token);
        enabled.RootElement.GetProperty("status").GetString().ShouldBe("active");
    }

    [Test]
    public async Task DisablingTheOnlyOfficer_OfATenantThatDoesNotReserveCompliance_IsTaken()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var id = await CreateAsync(token, tenant.PublicId, "Morgan Reid", "morgan@north.example");

        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{id}/disable", token, new { rowVersion = await RowVersion(id, token) }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task TheLastActiveOfficerOfAReservingTenant_IsNotDisabled_AndAnotherOneIs()
    {
        var tenant = await TestApp.CreateTenantAsync("North Advisory", "north-advisory");
        var token = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;
        var (morgan, _) = await ComplianceFixture.OfficerAsync(tenant, "Morgan Reid");
        await ComplianceFixture.ReserveAsync(tenant);

        var refused = await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{morgan}/disable", token,
            new { rowVersion = await RowVersion(morgan, token) });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using (var json = JsonDocument.Parse(await refused.Content.ReadAsStringAsync()))
        {
            json.RootElement.GetProperty("errors").EnumerateObject().SelectMany(property => property.Value.EnumerateArray())
                .Select(message => message.GetString()).ShouldBe(
                    ["Turn off reserved compliance for the tenant, or add another compliance officer, before disabling this one."]);
        }

        using (var item = await ReadItem(morgan, token))
        {
            item.RootElement.GetProperty("status").GetString().ShouldBe("active");
        }

        var (sam, _) = await ComplianceFixture.OfficerAsync(tenant, "Sam Okafor");
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{morgan}/disable", token,
            new { rowVersion = await RowVersion(morgan, token) })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await TenantAdminHttp.Send(HttpMethod.Post, $"{Path}/{sam}/disable", token,
            new { rowVersion = await RowVersion(sam, token) })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    internal static object Body(Guid tenantId, string name = "Morgan Reid", string email = "morgan@north.example") => new
    {
        tenantId,
        name,
        email,
        password = "Passw0rd!"
    };

    internal static async Task<Guid> CreateAsync(string token, Guid tenantId, string name, string email)
    {
        var response = await TenantAdminHttp.Send(HttpMethod.Post, Path, token, Body(tenantId, name, email));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetGuid();
    }

    internal static async Task<string> RowVersion(Guid id, string token)
    {
        using var item = await ReadItem(id, token);
        return item.RootElement.GetProperty("rowVersion").GetString()!;
    }

    private static async Task<JsonDocument> ReadItem(Guid id, string token)
    {
        var response = await TenantAdminHttp.Send(HttpMethod.Get, $"{Path}/{id}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static async Task<string[]> Names(string path, string token)
    {
        var response = await TenantAdminHttp.Send(HttpMethod.Get, path, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!).ToArray();
    }
}
