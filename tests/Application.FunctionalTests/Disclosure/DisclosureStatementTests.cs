using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R1, R5 to R12 and R35: a SystemAdmin writes the disclosure statement of a Tenant, each write a
/// new version, and the firm reads it with the advisory fee rates of the day.</summary>
[Parallelizable]
public class DisclosureStatementTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await Send(HttpMethod.Get, StatementPath(Guid.NewGuid()), null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, StatementPath(Guid.NewGuid(), 1), "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
        await PutStatementAsync(null, Guid.NewGuid(), StatementBody(0)).ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ATenantWithNothingWritten_ReadsVersion0_WithSevenEmptySections()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await GetAsync(world.AdviserToken.AccessToken, StatementPath(world.Tenant.PublicId));

        Names(item).ShouldBe(["version", "writtenAt", "changeNote", "sections", "advisoryFeeSchedules", "versions"]);
        item.GetProperty("version").GetInt32().ShouldBe(0);
        item.GetProperty("writtenAt").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("changeNote").ValueKind.ShouldBe(JsonValueKind.Null);
        Column(item.GetProperty("sections"), "section").ShouldBe(
            ["Products", "Limits", "Reliability", "Fees", "Conflicts", "Complaints", "Duties"]);
        Column(item.GetProperty("sections"), "stage").ShouldBe(
            [.. Enumerable.Repeat("NatureAndScope", 5), .. Enumerable.Repeat("Advice", 2)]);
        item.GetProperty("sections")[0].GetRawText().ShouldBe(
            """{"section":"Products","stage":"NatureAndScope","text":null,"changedIn":null}""");
        item.GetProperty("advisoryFeeSchedules").GetArrayLength().ShouldBe(0);
        item.GetProperty("versions").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task ThreeVersions_SayWhichOneChangedASection_AndEachReadsTheSameByItsNumber()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var id = world.Tenant.PublicId;

        await PutStatementAsync(system, id, StatementBody(0)).ShouldBeAsync(HttpStatusCode.NoContent);
        await PutStatementAsync(system, id, StatementBody(1, materialChanges: ["Fees"], changeNote: $" {FeeChange} "))
            .ShouldBeAsync(HttpStatusCode.NoContent);
        var corrected = StatementBody(2);
        corrected["sections"]![1]!["text"] = "We give no advice on insurance, loans, KiwiSaver or property.";
        await PutStatementAsync(system, id, corrected).ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await GetAsync(world.AdviserToken.AccessToken, StatementPath(id));
        item.GetProperty("version").GetInt32().ShouldBe(3);
        item.GetProperty("writtenAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        item.GetProperty("changeNote").ValueKind.ShouldBe(JsonValueKind.Null);
        Column(item.GetProperty("sections"), "changedIn").ShouldBe(["1", "1", null, "2", "1", "1", "1"]);
        item.GetProperty("sections")[1].GetProperty("text").GetString()
            .ShouldBe("We give no advice on insurance, loans, KiwiSaver or property.");
        var versions = item.GetProperty("versions");
        Names(versions[0]).ShouldBe(["version", "writtenAt", "materialChanges", "changeNote"]);
        Column(versions, "version").ShouldBe(["3", "2", "1"]);
        Column(versions, "changeNote").ShouldBe([null, FeeChange, null]);
        Texts(versions[0].GetProperty("materialChanges")).ShouldBeEmpty();
        Texts(versions[1].GetProperty("materialChanges")).ShouldBe(["Fees"]);
        Texts(versions[2].GetProperty("materialChanges")).ShouldBe(Six);

        var first = await GetAsync(world.AdviserToken.AccessToken, StatementPath(id, 1));
        Names(first).ShouldBe(["version", "writtenAt", "changeNote", "sections"]);
        first.GetProperty("version").GetInt32().ShouldBe(1);
        first.GetProperty("sections")[1].GetProperty("text").GetString().ShouldBe(TextOf("Limits"));
        Column(first.GetProperty("sections"), "changedIn").ShouldBe(["1", "1", null, "1", "1", "1", "1"]);
        foreach (var number in new[] { 0, 4, -1 })
        {
            await Send(HttpMethod.Get, StatementPath(id, number), world.AdviserToken.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task ADocumentEqualToTheCurrentOne_AndOneWithNoText_AreNewVersions_AndAStaleReplacesReturns409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await PutStatementAsync(system, world.Tenant.PublicId, StatementBody(0)).ShouldBeAsync(HttpStatusCode.NoContent);
        await PutStatementAsync(system, world.Tenant.PublicId, StatementBody(1)).ShouldBeAsync(HttpStatusCode.NoContent);
        await PutStatementAsync(system, world.Tenant.PublicId, StatementBody(2, [])).ShouldBeAsync(HttpStatusCode.NoContent);

        foreach (var replaces in new[] { 0, 2, 4 })
        {
            await PutStatementAsync(system, world.Tenant.PublicId, StatementBody(replaces)).ShouldBeStaleAsync();
        }

        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(3);
    }

    [Test]
    public async Task TwoFirstWritesAtOnce_StoreOne_AndTheOtherGets409()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => PutStatementAsync(system, world.Tenant.PublicId, StatementBody(0))));

        responses.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 409]);
        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task AWrongShape_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var cases = new (string[] Keys, Action<JsonObject> Change)[]
        {
            (["Replaces"], body => body.Remove("replaces")),
            (["Sections"], body => body.Remove("sections")),
            (["Sections"], body => body["sections"]!.AsArray().Add(null)),
            (["Sections"], body => body["sections"]![0]!["section"] = "products"),
            (["Sections"], body => body["sections"]![0]!["section"] = "0"),
            (["Sections"], body => body["sections"]![0]!["section"] = "Fees"),
            (["Sections"], body => body["sections"]![0]!["text"] = new string('a', 4001)),
            (["MaterialChanges"], body => body.Remove("materialChanges")),
            (["MaterialChanges"], body => body["materialChanges"] = new JsonArray("Reliability")),
            (["MaterialChanges"], body => body["materialChanges"] = new JsonArray("Fees", "Fees")),
            (["MaterialChanges"], body => body["materialChanges"] = new JsonArray("fees")),
            (["ChangeNote"], body => body["changeNote"] = new string('a', 1001))
        };

        foreach (var (keys, change) in cases)
        {
            var body = StatementBody(0);
            change(body);
            (await CustodialHttp.ErrorsAsync(await PutStatementAsync(system, world.Tenant.PublicId, body))).Keys
                .ShouldBe(keys, ignoreOrder: true);
        }

        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AFieldTheWriteDoesNotName_Returns400()
    {
        var world = await NominatedWorld.CreateAsync();
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;

        foreach (var field in new[] { "version", "tenantId", "changedIn", "writtenAt" })
        {
            var body = StatementBody(0);
            body[field] = null;
            await PutStatementAsync(system, world.Tenant.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        var section = StatementBody(0);
        section["sections"]![0]!["changedIn"] = 1;
        await PutStatementAsync(system, world.Tenant.PublicId, section).ShouldBeAsync(HttpStatusCode.BadRequest);
        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task TheFirmReadsItsOwn_AndOnlyASystemAdminWrites()
    {
        var world = await NominatedWorld.CreateAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        await WriteStatementAsync(world.Tenant.PublicId, 0);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var expected = (await GetAsync(system, StatementPath(world.Tenant.PublicId))).GetRawText();

        foreach (var token in new[] { world.TenantAdmin.AccessToken, world.AdviserToken.AccessToken, officer })
        {
            (await GetAsync(token, StatementPath(world.Tenant.PublicId))).GetRawText().ShouldBe(expected);
            await GetAsync(token, StatementPath(world.Tenant.PublicId, 1));
            await PutStatementAsync(token, world.Tenant.PublicId, StatementBody(1)).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        var customer = world.CustomerToken.AccessToken;
        await Send(HttpMethod.Get, StatementPath(world.Tenant.PublicId), customer).ShouldBeAsync(HttpStatusCode.Forbidden);
        await Send(HttpMethod.Get, StatementPath(world.Tenant.PublicId, 1), customer).ShouldBeAsync(HttpStatusCode.Forbidden);
        await PutStatementAsync(customer, world.Tenant.PublicId, StatementBody(1)).ShouldBeAsync(HttpStatusCode.Forbidden);
        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task TwoTenants_TheOtherTenantsId_Is404_ForTheFirm_AndEachKeepsItsOwn()
    {
        var north = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        await WriteStatementAsync(south.Tenant.PublicId, 0);

        foreach (var token in new[] { north.TenantAdmin.AccessToken, north.AdviserToken.AccessToken, officer })
        {
            (await GetAsync(token, StatementPath(north.Tenant.PublicId))).GetProperty("version").GetInt32().ShouldBe(0);
            await Send(HttpMethod.Get, StatementPath(south.Tenant.PublicId), token).ShouldBeAsync(HttpStatusCode.NotFound);
            await Send(HttpMethod.Get, StatementPath(south.Tenant.PublicId, 1), token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        (await GetAsync(system, StatementPath(south.Tenant.PublicId))).GetProperty("version").GetInt32().ShouldBe(1);
        await Send(HttpMethod.Get, StatementPath(Guid.NewGuid()), system).ShouldBeAsync(HttpStatusCode.NotFound);
        await PutStatementAsync(system, Guid.NewGuid(), StatementBody(0)).ShouldBeAsync(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ASystemAdmin_WritesTheStatementOfADisabledTenant()
    {
        var world = await NominatedWorld.CreateAsync();
        await TenantDisabler.DisableAsync(world.Tenant.Id);

        await WriteStatementAsync(world.Tenant.PublicId, 0);

        (await StoredAsync<DisclosureStatementVersion>(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task TheRead_ShowsTheAdvisoryFeeRowOfTheDay_ForEachCurrency_AndNoPendingOne()
    {
        var world = await NominatedWorld.CreateAsync();
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");
        var today = AdvisoryFeeHttp.Today;
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "USD", today, AdvisoryFeeDb.S2);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", today.AddDays(-30), AdvisoryFeeDb.S2);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", today.AddDays(-1), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", today.AddDays(1), AdvisoryFeeDb.S2);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "AUD", today.AddDays(1), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(south.Tenant.Id, "GBP", today.AddDays(-1), AdvisoryFeeDb.S1);
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);

        var schedules = (await GetAsync(officer, StatementPath(world.Tenant.PublicId))).GetProperty("advisoryFeeSchedules");

        Names(schedules[0]).ShouldBe(["currency", "effectiveFrom", "bands"]);
        Column(schedules, "currency").ShouldBe(["NZD", "USD"]);
        Column(schedules, "effectiveFrom").ShouldBe([$"{today.AddDays(-1):yyyy-MM-dd}", $"{today:yyyy-MM-dd}"]);
        var bands = schedules[0].GetProperty("bands").EnumerateArray()
            .Select(band => (band.GetProperty("from").GetDecimal(), band.GetProperty("ratePercent").GetDecimal()));
        bands.ShouldBe([(0m, 1m), (500_000m, 0.75m)]);
    }
}
