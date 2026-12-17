using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Enums;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance.RelianceFixture;

namespace MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R1, R9, R10: change and end a reliance arrangement.</summary>
[Parallelizable]
public class RelianceArrangementChangeTests : TestBase
{
    private static Dictionary<string, object?> Change(string rowVersion, string firmName = "Kauri Wealth Ltd") => new()
    {
        ["firmName"] = firmName,
        ["country"] = "NZ",
        ["registration"] = null,
        ["agreedOn"] = "2026-02-15",
        ["note"] = "Checked again.",
        ["rowVersion"] = rowVersion
    };

    private static Dictionary<string, object?> End(string rowVersion, string endedOn = "2026-09-30") => new()
    {
        ["endedOn"] = endedOn,
        ["note"] = "Kauri Wealth Limited was removed from the register.",
        ["rowVersion"] = rowVersion
    };

    private static string RowVersionOf(JsonElement item) => item.GetProperty("rowVersion").GetString()!;

    [Test]
    public async Task AChange_ReplacesTheFiveFields_KeepsTheDirectionAndTheBasis_AndAStaleRowVersionAnswers409()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);
        var before = RowVersionOf(await GetAsync(token, id));

        (await Send(HttpMethod.Put, ItemPath(id), token, Change(before))).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await GetAsync(token, id);
        item.GetProperty("firmName").GetString().ShouldBe("Kauri Wealth Ltd");
        item.GetProperty("registration").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("agreedOn").GetString().ShouldBe("2026-02-15");
        item.GetProperty("note").GetString().ShouldBe("Checked again.");
        item.GetProperty("direction").GetString().ShouldBe("Inward");
        item.GetProperty("basis").GetString().ShouldBe("ReportingEntity");
        RowVersionOf(item).ShouldNotBe(before);
        var stale = await Send(HttpMethod.Put, ItemPath(id), token, Change(before, "Other"));
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await EvidenceHttp.CodeAsync(stale)).ShouldBe("stale_row_version");
    }

    [TestCase("direction", "Outward")]
    [TestCase("basis", "Agent")]
    public async Task ADirectionOrABasisInTheBodyOfAChange_Answers400(string field, string value)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);
        var body = Change(RowVersionOf(await GetAsync(token, id)));
        body[field] = value;

        (await Send(HttpMethod.Put, ItemPath(id), token, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await GetAsync(token, id)).GetProperty("firmName").GetString().ShouldBe(Kauri);
    }

    [TestCase("note", null, "Note")]
    [TestCase("firmName", "", "FirmName")]
    [TestCase("agreedOn", "2026-02-30", "AgreedOn")]
    [TestCase("rowVersion", null, "RowVersion")]
    public async Task AChangeThatBreaksARule_Answers400AtTheField(string field, string? value, string key)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);
        var body = Change(RowVersionOf(await GetAsync(token, id)));
        body[field] = value;

        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Put, ItemPath(id), token, body))).ShouldBe([key]);
    }

    [Test]
    public async Task AnOverseasEquivalent_ChangedToNewZealand_Answers400AtTheCountry()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token, basis: RelianceBasis.OverseasEquivalent);

        var response = await Send(HttpMethod.Put, ItemPath(id), token, Change(RowVersionOf(await GetAsync(token, id))));

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe(["Country"]);
    }

    [Test]
    public async Task AnEnd_KeepsTheDayWhoWhenAndTheNote_AndTheListFiltersIt()
    {
        var world = await NominatedWorld.CreateAsync();
        var (officer, token) = await OfficerAsync(world.Tenant, "Morgan Reid");
        var id = await ArrangementAsync(token);
        await ArrangementAsync(token, RelianceDirection.Outward, firmName: Harbour);

        (await Send(HttpMethod.Post, EndPath(id), token, End(RowVersionOf(await GetAsync(token, id)))))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var item = await GetAsync(world.AdviserToken.AccessToken, id);
        item.GetProperty("status").GetString().ShouldBe("Ended");
        var ended = item.GetProperty("ended");
        ended.GetProperty("on").GetString().ShouldBe("2026-09-30");
        ended.GetProperty("by").GetProperty("id").GetGuid().ShouldBe(officer.PublicId);
        ended.GetProperty("by").GetProperty("name").GetString().ShouldBe("Morgan Reid");
        ended.GetProperty("at").GetString()!.ShouldEndWith("Z");
        ended.GetProperty("note").GetString().ShouldBe("Kauri Wealth Limited was removed from the register.");
        FirmNames(await ListAsync(token, "?status=Ended")).ShouldBe([Kauri]);
        FirmNames(await ListAsync(token, "?status=InForce")).ShouldBe([Harbour]);
    }

    [Test]
    public async Task ASecondEnd_AndAChangeAfterTheEnd_Answer400AtTheStatus()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);
        await Send(HttpMethod.Post, EndPath(id), token, End(RowVersionOf(await GetAsync(token, id))));
        var current = RowVersionOf(await GetAsync(token, id));

        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, EndPath(id), token, End(current)))).ShouldBe(["Status"]);
        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Put, ItemPath(id), token, Change(current)))).ShouldBe(["Status"]);
    }

    [TestCase("2026-02-28", "EndedOn")]
    [TestCase("30 September 2026", "EndedOn")]
    [TestCase(null, "EndedOn")]
    public async Task AnEndOnADayOutOfItsRange_Answers400AtEndedOn(string? endedOn, string key)
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);

        var response = await Send(HttpMethod.Post, EndPath(id), token, End(RowVersionOf(await GetAsync(token, id)), endedOn!));

        (await EvidenceHttp.ErrorKeysAsync(response)).ShouldBe([key]);
    }

    [Test]
    public async Task AnEndAfterTheDayAfterToday_AnEndWithNoNote_AndAStaleEnd_AreRefused()
    {
        var world = await NominatedWorld.CreateAsync();
        var token = world.TenantAdmin.AccessToken;
        var id = await ArrangementAsync(token);
        var rowVersion = RowVersionOf(await GetAsync(token, id));
        var later = End(rowVersion, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd"));
        var noNote = End(rowVersion);
        noNote["note"] = " ";

        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, EndPath(id), token, later))).ShouldBe(["EndedOn"]);
        (await EvidenceHttp.ErrorKeysAsync(await Send(HttpMethod.Post, EndPath(id), token, noNote))).ShouldBe(["Note"]);
        await Send(HttpMethod.Put, ItemPath(id), token, Change(rowVersion));
        (await Send(HttpMethod.Post, EndPath(id), token, End(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task AnAdviser_AndATenantAdminOfAReservingTenant_Get403_OnTheChangeAndTheEnd()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await OfficerAsync(world.Tenant);
        var id = await ArrangementAsync(officer);
        var rowVersion = RowVersionOf(await GetAsync(officer, id));
        await ComplianceFixture.ReserveAsync(world.Tenant);

        foreach (var token in new[] { world.AdviserToken.AccessToken, world.TenantAdmin.AccessToken })
        {
            (await Send(HttpMethod.Put, ItemPath(id), token, Change(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await Send(HttpMethod.Post, EndPath(id), token, End(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await Send(HttpMethod.Put, ItemPath(id), null, Change(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Send(HttpMethod.Post, EndPath(id), null, End(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task AnArrangementOfAnotherTenant_AndAnUnknownId_Answer404_OnTheChangeAndTheEnd()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var southId = await ArrangementAsync(south.TenantAdmin.AccessToken);
        var rowVersion = RowVersionOf(await GetAsync(south.TenantAdmin.AccessToken, southId));
        var token = north.TenantAdmin.AccessToken;

        foreach (var id in new[] { southId, Guid.NewGuid() })
        {
            (await Send(HttpMethod.Put, ItemPath(id), token, Change(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await Send(HttpMethod.Post, EndPath(id), token, End(rowVersion))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await GetAsync(south.TenantAdmin.AccessToken, southId)).GetProperty("status").GetString().ShouldBe("InForce");
    }
}
