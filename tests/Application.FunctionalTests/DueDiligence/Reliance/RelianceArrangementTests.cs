using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Application.FunctionalTests.Users.TenantAdmins;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.RelianceFixture;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R1, R5 to R8, R11: create, read and list the reliance arrangements of a Tenant.</summary>
[Parallelizable]
public class RelianceArrangementTests : TestBase
{
    [Test]
    public async Task AnOfficer_CreatesAnInwardArrangement_AndTheItemReturnsIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var (officer, token) = await OfficerAsync(world.Tenant);

        var response = await Send(HttpMethod.Post, ArrangementsPath, token, Body());
        var id = await EvidenceHttp.CreatedIdAsync(response);

        var item = await GetAsync(token, id);
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("direction").GetString().ShouldBe("Inward");
        item.GetProperty("basis").GetString().ShouldBe("ReportingEntity");
        item.GetProperty("firmName").GetString().ShouldBe(Kauri);
        item.GetProperty("country").GetString().ShouldBe("NZ");
        item.GetProperty("countryName").GetString().ShouldBe("New Zealand");
        item.GetProperty("registration").GetString().ShouldBe("FSP000000");
        item.GetProperty("agreedOn").GetString().ShouldBe("2026-03-01");
        item.GetProperty("note").GetString().ShouldBe(InwardNote);
        item.GetProperty("status").GetString().ShouldBe("InForce");
        item.GetProperty("createdBy").GetProperty("id").GetGuid().ShouldBe(officer.PublicId);
        item.GetProperty("createdBy").GetProperty("name").GetString().ShouldBe("Morgan Reid");
        item.GetProperty("createdAt").GetString()!.ShouldEndWith("Z");
        item.GetProperty("ended").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("verificationsInForce").GetInt32().ShouldBe(0);
        item.GetProperty("recordsAwaited").GetInt32().ShouldBe(0);
        item.GetProperty("filesMade").GetInt32().ShouldBe(0);
        item.GetProperty("rowVersion").GetString().ShouldNotBeNullOrEmpty();
    }

    [Test]
    public async Task AnOutwardArrangement_TakesNoNote_AndAnOverseasEquivalentElsewhere_IsTaken()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var outward = Body("Outward", "BusinessGroupMember", Harbour);
        outward.Remove("registration");

        var outwardId = await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, token, outward));
        var overseasId = await EvidenceHttp.CreatedIdAsync(
            await Send(HttpMethod.Post, ArrangementsPath, token, Body(basis: "OverseasEquivalent", country: "au")));

        var item = await GetAsync(token, outwardId);
        item.GetProperty("direction").GetString().ShouldBe("Outward");
        item.GetProperty("note").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("registration").ValueKind.ShouldBe(JsonValueKind.Null);
        (await GetAsync(token, overseasId)).GetProperty("country").GetString().ShouldBe("AU");
    }

    [Test]
    public async Task ATenantAdmin_Writes_AndAnAdviser_Reads_ButGets403OnTheCreate()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await ArrangementAsync(world.TenantAdmin.AccessToken);
        var adviser = world.AdviserToken.AccessToken;

        (await GetAsync(adviser, id)).GetProperty("note").GetString().ShouldBe(InwardNote);
        FirmNames(await ListAsync(adviser)).ShouldBe([Kauri]);
        (await Send(HttpMethod.Post, ArrangementsPath, adviser, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ATenantAdminOfATenantThatReservesCompliance_Reads_ButGets403OnTheCreate()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await OfficerAsync(world.Tenant);
        var id = await ArrangementAsync(officer);
        await ComplianceFixture.ReserveAsync(world.Tenant);
        var admin = world.TenantAdmin.AccessToken;

        (await GetAsync(admin, id)).GetProperty("id").GetGuid().ShouldBe(id);
        (await Send(HttpMethod.Post, ArrangementsPath, admin, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await EvidenceHttp.CreatedIdAsync(await Send(HttpMethod.Post, ArrangementsPath, officer, Body()));
    }

    [Test]
    public async Task ASystemAdminAndACustomer_Get403_AndNoBearer_Gets401()
    {
        var world = await NominatedWorld.CreateAsync();
        var id = await ArrangementAsync(world.TenantAdmin.AccessToken);
        var systemAdmin = (await TenantAdminHttp.SignInSystemAdmin()).AccessToken;

        foreach (var token in new[] { systemAdmin, world.CustomerToken.AccessToken })
        {
            (await Send(HttpMethod.Get, ArrangementsPath, token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Get, ItemPath(id), token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Post, ArrangementsPath, token, Body())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await Send(HttpMethod.Get, ArrangementsPath, null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Get, ItemPath(id), null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Post, ArrangementsPath, null, Body())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnArrangementOfAnotherTenant_AndAnUnknownId_Answer404_AndAreNotListed()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var southId = await ArrangementAsync(south.TenantAdmin.AccessToken, firmName: "South Partner Limited");
        await ArrangementAsync(north.TenantAdmin.AccessToken);

        (await Send(HttpMethod.Get, ItemPath(southId), north.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Send(HttpMethod.Get, ItemPath(Guid.NewGuid()), north.TenantAdmin.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        FirmNames(await ListAsync(north.AdviserToken.AccessToken)).ShouldBe([Kauri]);
    }

    [TestCase("direction", "Sideways", "Direction")]
    [TestCase("direction", null, "Direction")]
    [TestCase("basis", "Friend", "Basis")]
    [TestCase("basis", null, "Basis")]
    [TestCase("firmName", "  ", "FirmName")]
    [TestCase("country", "XX", "Country")]
    [TestCase("country", null, "Country")]
    [TestCase("registration", " ", "Registration")]
    [TestCase("agreedOn", "1 March 2026", "AgreedOn")]
    [TestCase("agreedOn", null, "AgreedOn")]
    [TestCase("agreedOn", "1899-12-31", "AgreedOn")]
    [TestCase("note", null, "Note")]
    public async Task AFieldThatBreaksItsRule_Answers400AtTheField(string field, string? value, string key)
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body[field] = value;

        var response = await Send(HttpMethod.Post, ArrangementsPath, world.TenantAdmin.AccessToken, body);

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe([key]);
    }

    [Test]
    public async Task AnOverseasEquivalent_OutwardOrInNewZealand_Answers400()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;

        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, ArrangementsPath, token, Body("Outward", "OverseasEquivalent", country: "AU"))))
            .ShouldBe(["Basis"]);
        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, ArrangementsPath, token, Body(basis: "OverseasEquivalent"))))
            .ShouldBe(["Country"]);
    }

    [Test]
    public async Task AnAgreedOnAfterTheDayAfterToday_Answers400()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body["agreedOn"] = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd");

        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, ArrangementsPath, world.TenantAdmin.AccessToken, body)))
            .ShouldBe(["AgreedOn"]);
    }

    [Test]
    public async Task AFieldTheRuleDoesNotName_Answers400_AndNothingIsStored()
    {
        var world = await NominatedWorld.CreateAsync();
        var body = Body();
        body["status"] = "Ended";

        var response = await Send(HttpMethod.Post, ArrangementsPath, world.TenantAdmin.AccessToken, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await TestApp.CountAsync<RelianceArrangement>()).ShouldBe(0);
    }

    [Test]
    public async Task The501stArrangementOfATenant_Answers400()
    {
        var world = await NominatedWorld.CreateAsync();
        using (var scope = FunctionalTestSetup.ScopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            foreach (var index in Enumerable.Range(0, RelianceArrangement.MaxPerTenant))
            {
                var row = RelianceArrangement.Create(
                    world.Tenant.Id, RelianceDirection.Outward, RelianceBasis.ReportingEntity, $"Firm {index}", "NZ", null,
                    new DateOnly(2026, 3, 1), null, world.Adviser.Id, world.Adviser.Name, DateTimeOffset.UtcNow);
                row.CreatedBy = "test";
                db.RelianceArrangements.Add(row);
            }

            await db.SaveChangesAsync();
        }

        var response = await Send(HttpMethod.Post, ArrangementsPath, world.TenantAdmin.AccessToken, Body());

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Arrangements"]);
    }

    [Test]
    public async Task TheList_IsInTheOrderOfTheFirmNameWithoutRegardToCase_AndFiltersByEachField()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        await ArrangementAsync(token, firmName: "kauri wealth");
        await ArrangementAsync(token, basis: RelianceBasis.Agent, firmName: "Example Onboarding Services");
        await ArrangementAsync(token, RelianceDirection.Outward, RelianceBasis.BusinessGroupMember, "Harbour Trustees");
        await ArrangementAsync(token, basis: RelianceBasis.OverseasEquivalent, firmName: "Aussie Super Pty");

        var all = await ListAsync(token);
        FirmNames(all).ShouldBe(["Aussie Super Pty", "Example Onboarding Services", "Harbour Trustees", "kauri wealth"]);
        all.GetProperty("totalCount").GetInt32().ShouldBe(4);
        all.GetProperty("page").GetInt32().ShouldBe(1);
        all.GetProperty("pageSize").GetInt32().ShouldBe(20);
        FirmNames(await ListAsync(token, "?direction=Outward")).ShouldBe(["Harbour Trustees"]);
        FirmNames(await ListAsync(token, "?status=InForce")).Length.ShouldBe(4);
        FirmNames(await ListAsync(token, "?status=Ended")).ShouldBeEmpty();
        FirmNames(await ListAsync(token, "?basis=Agent,OverseasEquivalent"))
            .ShouldBe(["Aussie Super Pty", "Example Onboarding Services"]);
        FirmNames(await ListAsync(token, "?search=WEALTH")).ShouldBe(["kauri wealth"]);
        FirmNames(await ListAsync(token, "?pageSize=1&page=2")).ShouldBe(["Example Onboarding Services"]);
    }

    [TestCase("?direction=Up", "Direction")]
    [TestCase("?status=Open", "Status")]
    [TestCase("?basis=Agent,Friend", "Basis")]
    public async Task AnUnknownNameInAFilter_Answers400AtIt(string query, string key)
    {
        var world = await NominatedWorld.CreateAsync();

        var response = await Send(HttpMethod.Get, ArrangementsPath + query, world.TenantAdmin.AccessToken);

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe([key]);
    }
}
