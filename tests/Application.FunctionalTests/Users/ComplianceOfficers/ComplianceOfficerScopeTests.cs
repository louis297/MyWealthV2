using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;

/// <summary>Compliance-role R9 to R11: an officer reads and lists every Customer of the Tenant and prepares any record
/// with <c>due-diligence.manage</c>, and writes no Customer.</summary>
[Parallelizable]
public class ComplianceOfficerScopeTests : TestBase
{
    [Test]
    public async Task AnOfficer_ListsAndReadsEveryCustomerOfTheTenant_ADisabledOneAndOneOfEachAdviser()
    {
        var world = await NominatedWorld.CreateAsync();
        await DisableAsync(world.OtherCustomer.PublicId);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        var list = await Send(HttpMethod.Get, "/users/customers?pageSize=100", officer);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var ids = json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
        ids.ShouldContain(world.Customer.PublicId);
        ids.ShouldContain(world.OtherCustomer.PublicId);

        var byAdviser = await Send(HttpMethod.Get, $"/users/customers?adviserId={world.Adviser.PublicId}", officer);
        byAdviser.StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var customer in new[] { world.Customer, world.OtherCustomer })
        {
            var item = await Send(HttpMethod.Get, $"/users/customers/{customer.PublicId}", officer);
            item.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var read = JsonDocument.Parse(await item.Content.ReadAsStringAsync());
            read.RootElement.TryGetProperty("dueDiligence", out _).ShouldBeTrue();
            read.RootElement.TryGetProperty("restricted", out _).ShouldBeTrue();
        }
    }

    [Test]
    public async Task ACustomerOfAnotherTenant_AnUnknownIdAndAPersonWhoIsNotACustomer_Return404()
    {
        var world = await NominatedWorld.CreateAsync();
        var other = await NominatedWorld.CreateAsync("South Co", "south-co");
        var (officerId, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        foreach (var id in new[] { other.Customer.PublicId, Guid.NewGuid(), world.Adviser.PublicId, officerId })
        {
            (await Send(HttpMethod.Get, $"/users/customers/{id}", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        foreach (var id in new[] { other.Customer.PublicId, Guid.NewGuid() })
        {
            (await Send(HttpMethod.Get, DueDiligenceHttp.Path(id), officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, EvidenceHttp.EvidencePath(id), officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, $"/users/customers/{id}/relationship-ends", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Get, $"/users/customers/{id}/account-activity", officer)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var list = await Send(HttpMethod.Get, "/users/customers?pageSize=100", officer);
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid())
            .ShouldNotContain(other.Customer.PublicId);
    }

    [Test]
    public async Task AnOfficer_WritesNoCustomer_AndNoTaxProfile()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var customer = world.Customer.PublicId;
        var rowVersion = "AAAAAAAAAAA=";

        (await Send(HttpMethod.Post, "/users/customers", officer, new
        {
            name = "New One", email = "new@north.example", password = "Passw0rd!", adviserId = world.Adviser.PublicId
        })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Put, $"/users/customers/{customer}", officer, new { name = "X", rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/users/customers/{customer}/disable", officer, new { rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/users/customers/{customer}/enable", officer, new { rowVersion }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Get, $"/users/customers/{customer}/tax-profile", officer))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Put, $"/users/customers/{customer}/tax-profile", officer, new { }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Put, $"/users/customers/{customer}/automatic-reports/{Guid.NewGuid()}", officer, new { enabled = true }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnOfficer_ReadsTheEndsOfARelationship_AndStatesNone()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var customer = world.Customer.PublicId;

        (await Send(HttpMethod.Get, $"/users/customers/{customer}/relationship-ends", officer))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Post, $"/users/customers/{customer}/relationship-ends", officer,
            new { endedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), note = "Ended." }))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Send(HttpMethod.Post, $"/users/customers/{customer}/relationship-ends/{Guid.NewGuid()}/withdraw", officer,
            new { note = "Withdrawn." })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task AnOfficer_ReadsAndPreparesTheRecordOfACustomerOfAnyAdviser()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var customer = world.OtherCustomer.PublicId;

        (await Send(HttpMethod.Get, DueDiligenceHttp.Path(customer), officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await DueDiligenceHttp.SaveAsync(officer, customer);
        (await Send(HttpMethod.Get, EvidenceHttp.EvidencePath(customer), officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, DecisionHttp.SubmissionsPath(customer), officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, $"{DueDiligenceHttp.Path(customer)}/review", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, "/review-reasons", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Send(HttpMethod.Get, $"/users/customers/{customer}/account-activity", officer)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> Send(HttpMethod method, string path, string token, object? body = null) =>
        TenantAdminHttp.Send(method, path, token, body);

    private static async Task DisableAsync(Guid customerId)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var person = await db.DomainUsers.SingleAsync(row => row.PublicId == customerId && row.Role == UserRole.Customer);
        person.Disable();
        await db.SaveChangesAsync();
    }
}
