using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R1, R2, R12, R17 to R22 and R37: a person of the firm records that a Customer was given
/// disclosure, and the firm reads the line with the words of the versions it names.</summary>
[Parallelizable]
public class DisclosureLineTests : TestBase
{
    [Test]
    public async Task WithoutBearer_Returns401_Not302()
    {
        await PostLineAsync(null, Guid.NewGuid(), LineBody(["Fees"])).ShouldBeAsync(HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, LinePath(Guid.NewGuid(), Guid.NewGuid()), "not-a-token").ShouldBeAsync(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ALine_ReadsWhatWasGiven_InTheWordsOfItsVersions_WithTheRatesOfItsDay()
    {
        var world = await WrittenAsync();
        var customer = world.Customer.PublicId;
        var alex = world.AdviserToken.AccessToken;
        await WrittenOnAsync(world.Tenant.Id, 1, Today.AddDays(-9));
        await AdviserWrittenOnAsync(world.Adviser.Id, 1, Today.AddDays(-9));
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-30), AdvisoryFeeDb.S1);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-2), AdvisoryFeeDb.S2);
        var body = LineBody(["Fees", "Products", "Conflicts"], 1, world.Adviser.PublicId, 1, Today.AddDays(-5));
        body["note"] = "  By email. ";
        var id = await RecordAsync(alex, customer, body);

        // A later version, a new name of the Adviser and one of the firm come after the giving.
        await WriteStatementAsync(world.Tenant.PublicId, 1, ["Limits"]);
        await RenameAsync(world.Adviser.PublicId, "Changed Name");

        var item = await GetAsync(alex, LinePath(customer, id));

        Names(item).ShouldBe(
        [
            "id", "givenOn", "channel", "inWriting", "writtenOffered", "firm", "statement", "advisoryFeeSchedules", "adviser", "note",
            "recordedBy", "recordedAt", "acknowledgement", "withdrawn"
        ]);
        item.GetProperty("id").GetGuid().ShouldBe(id);
        item.GetProperty("givenOn").GetString().ShouldBe($"{Today.AddDays(-5):yyyy-MM-dd}");
        item.GetProperty("channel").GetString().ShouldBe("Email");
        item.GetProperty("inWriting").GetBoolean().ShouldBeTrue();
        item.GetProperty("writtenOffered").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("firm").GetString().ShouldBe("North Advisory");
        var statement = item.GetProperty("statement");
        statement.GetProperty("version").GetInt32().ShouldBe(1);
        Column(statement.GetProperty("sections"), "section").ShouldBe(["Products", "Fees", "Conflicts"]);
        Column(statement.GetProperty("sections"), "text").ShouldBe([TextOf("Products"), TextOf("Fees"), TextOf("Conflicts")]);
        Names(statement.GetProperty("sections")[0]).ShouldBe(["section", "stage", "text"]);
        Column(item.GetProperty("advisoryFeeSchedules"), "effectiveFrom").ShouldBe([$"{Today.AddDays(-30):yyyy-MM-dd}"]);
        item.GetProperty("adviser").GetRawText().ShouldBe(
            $$"""{"id":"{{world.Adviser.PublicId}}","name":"{{world.Adviser.Name}}","version":1,"financialAdviser":true,"reliability":"Censured on 1 March 2026."}""");
        item.GetProperty("note").GetString().ShouldBe("By email.");
        item.GetProperty("recordedBy").GetRawText().ShouldBe(
            $$"""{"id":"{{world.Adviser.PublicId}}","name":"{{world.Adviser.Name}}"}""");
        item.GetProperty("recordedAt").GetDateTimeOffset().ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
        item.GetProperty("acknowledgement").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("withdrawn").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task ALineWithoutFees_LeavesTheRatesOut_AndOneOfAnAdviserOnlyHasNoStatement()
    {
        var world = await WrittenAsync();
        var admin = world.TenantAdmin.AccessToken;
        var told = LineBody(["Duties"]);
        told["inWriting"] = false;
        told["writtenOffered"] = true;
        var first = await RecordAsync(admin, world.Customer.PublicId, told);
        var second = await RecordAsync(admin, world.Customer.PublicId, LineBody([], null, world.Adviser.PublicId, 1));

        var item = await GetAsync(admin, LinePath(world.Customer.PublicId, first));
        Names(item).ShouldNotContain("advisoryFeeSchedules");
        item.GetProperty("writtenOffered").GetBoolean().ShouldBeTrue();
        item.GetProperty("adviser").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("recordedBy").GetProperty("name").GetString().ShouldNotBe(world.Adviser.Name);

        item = await GetAsync(admin, LinePath(world.Customer.PublicId, second));
        item.GetProperty("statement").ValueKind.ShouldBe(JsonValueKind.Null);
        Names(item).ShouldNotContain("advisoryFeeSchedules");
        item.GetProperty("adviser").GetProperty("version").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task AWrongShape_Returns400_AtItsKey_AndStoresNothing()
    {
        var world = await WrittenAsync();
        var cases = new (string[] Keys, Action<JsonObject> Change)[]
        {
            (["GivenOn"], body => body.Remove("givenOn")),
            (["GivenOn"], body => body["givenOn"] = "2026-02-30"),
            (["GivenOn"], body => body["givenOn"] = "1899-12-31"),
            (["GivenOn"], body => body["givenOn"] = $"{Today.AddDays(3):yyyy-MM-dd}"),
            (["GivenOn"], body => body["givenOn"] = $"{Today.AddDays(-3):yyyy-MM-dd}"),
            (["Channel"], body => body.Remove("channel")),
            (["Channel"], body => body["channel"] = "email"),
            (["InWriting"], body => body.Remove("inWriting")),
            (["WrittenOffered"], body => body["writtenOffered"] = false),
            (["WrittenOffered"], body => body["inWriting"] = false),
            (["StatementVersion"], body => body.Remove("statementVersion")),
            (["StatementVersion"], body => body["sections"] = new JsonArray()),
            (["StatementVersion"], body => body["statementVersion"] = 0),
            (["StatementVersion"], body => body["statementVersion"] = 2),
            (["Sections"], body => body["sections"] = new JsonArray("Fees", "Fees")),
            (["Sections"], body => body["sections"] = new JsonArray("fees")),
            (["Sections"], body => body["sections"] = new JsonArray("Reliability")),
            (["AdviserVersion"], body => body.Remove("adviserVersion")),
            (["AdviserVersion"], body => body["adviserId"] = null),
            (["AdviserVersion"], body => body["adviserVersion"] = 0),
            (["AdviserVersion"], body => body["adviserVersion"] = 2),
            (["Note"], body => body["note"] = new string('a', 1001))
        };

        foreach (var (keys, change) in cases)
        {
            var body = LineBody(["Fees"], 1, world.Adviser.PublicId, 1);
            change(body);
            (await CustodialHttp.ErrorsAsync(await PostLineAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body))).Keys
                .ShouldBe(keys, ignoreOrder: true, body.ToJsonString());
        }

        var nothing = LineBody([], null);
        (await CustodialHttp.ErrorsAsync(await PostLineAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, nothing))).Keys
            .ShouldBe(["Sections"]);
        foreach (var field in new[] { "id", "customerId", "recordedBy", "acknowledgement" })
        {
            var body = LineBody(["Fees"]);
            body[field] = null;
            await PostLineAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, body).ShouldBeAsync(HttpStatusCode.BadRequest);
        }

        (await StoredAsync<DisclosureLine>(world.Tenant.Id)).ShouldBe(0);
    }

    [Test]
    public async Task AnAdviserNamesOnlyThemself_AndATenantAdminAnyAdviserOfTheFirm()
    {
        var world = await WrittenAsync();
        var south = await WrittenAsync("South Advisory", "south-advisory");
        var admin = world.TenantAdmin.AccessToken;
        var bob = world.OtherCustomer.AdviserId!.Value;
        var bobId = await PublicIdAsync(bob);
        await WriteAdviserAsync(admin, bobId, 0);

        await ShouldRefuseAsync(world.AdviserToken.AccessToken, bobId);
        await ShouldRefuseAsync(world.AdviserToken.AccessToken, Guid.NewGuid());
        await ShouldRefuseAsync(admin, south.Adviser.PublicId);
        await ShouldRefuseAsync(admin, world.Customer.PublicId);
        await RecordAsync(admin, world.Customer.PublicId, LineBody([], null, bobId, 1));

        async Task ShouldRefuseAsync(string token, Guid adviserId) =>
            (await CustodialHttp.ErrorsAsync(
                await PostLineAsync(token, world.Customer.PublicId, LineBody([], null, adviserId, 1)))).Keys.ShouldBe(["AdviserId"]);
    }

    [Test]
    public async Task AnEarlierVersion_AndADisabledCustomer_AreTaken_AndAnEqualRequestMakesASecondLine()
    {
        var world = await WrittenAsync();
        await WriteStatementAsync(world.Tenant.PublicId, 1);
        await DisableAsync(world.Customer.PublicId);

        var first = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, LineBody(["Fees"]));
        var second = await RecordAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, LineBody(["Fees"]));

        second.ShouldNotBe(first);
        (await StoredAsync<DisclosureLine>(world.Tenant.Id)).ShouldBe(2);
    }

    [Test]
    public async Task AnOfficerReadsAndDoesNotWrite_AndACustomerAndASystemAdminDoNeither()
    {
        var world = await WrittenAsync();
        var (_, officer) = await ComplianceFixture.OfficerAsync(world.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var customer = world.Customer.PublicId;
        var id = await RecordAsync(world.AdviserToken.AccessToken, customer, LineBody(["Fees"]));

        (await GetAsync(officer, LinePath(customer, id))).GetProperty("id").GetGuid().ShouldBe(id);
        await PostLineAsync(officer, customer, LineBody(["Fees"])).ShouldBeAsync(HttpStatusCode.Forbidden);
        foreach (var token in new[] { world.CustomerToken.AccessToken, system })
        {
            await Send(HttpMethod.Get, LinePath(customer, id), token).ShouldBeAsync(HttpStatusCode.Forbidden);
            await PostLineAsync(token, customer, LineBody(["Fees"])).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        (await StoredAsync<DisclosureLine>(world.Tenant.Id)).ShouldBe(1);
    }

    [Test]
    public async Task ACustomerOfAnotherAdviserOrTenant_AndALineOfAnotherCustomer_Return404()
    {
        var north = await WrittenAsync();
        var south = await WrittenAsync("South Advisory", "south-advisory");
        var line = await RecordAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, LineBody(["Fees"]));
        var southLine = await RecordAsync(south.TenantAdmin.AccessToken, south.Customer.PublicId, LineBody(["Fees"]));
        var alex = north.AdviserToken.AccessToken;

        // Another Adviser's Customer, for an Adviser.
        await Send(HttpMethod.Get, LinePath(north.OtherCustomer.PublicId, line), alex).ShouldBeAsync(HttpStatusCode.NotFound);
        await PostLineAsync(alex, north.OtherCustomer.PublicId, LineBody(["Fees"])).ShouldBeAsync(HttpStatusCode.NotFound);

        // Another Tenant's Customer, an id that is not a Customer, and an unknown one.
        foreach (var id in new[] { south.Customer.PublicId, north.Adviser.PublicId, Guid.NewGuid() })
        {
            await Send(HttpMethod.Get, LinePath(id, southLine), north.TenantAdmin.AccessToken).ShouldBeAsync(HttpStatusCode.NotFound);
            await PostLineAsync(north.TenantAdmin.AccessToken, id, LineBody(["Fees"])).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        // A line that is not of the Customer in the path.
        foreach (var id in new[] { line, southLine, Guid.NewGuid() })
        {
            await Send(HttpMethod.Get, LinePath(north.Customer.PublicId, id), alex).ShouldBeAsync(HttpStatusCode.NotFound);
        }
    }

    [Test]
    public async Task AnAcknowledgement_IsAddedOnce_AndTheLineSaysIt()
    {
        var world = await WrittenAsync();
        var customer = world.Customer.PublicId;
        var admin = world.TenantAdmin.AccessToken;
        var id = await RecordAsync(world.AdviserToken.AccessToken, customer, LineBody(["Fees"]));
        var body = new JsonObject
        {
            ["acknowledgedOn"] = $"{Today.AddDays(1):yyyy-MM-dd}", ["channel"] = "Phone", ["note"] = " Received, thank you. "
        };

        await ActAsync(admin, customer, id, "acknowledgement", body).ShouldBeAsync(HttpStatusCode.NoContent);

        var acknowledgement = (await GetAsync(admin, LinePath(customer, id))).GetProperty("acknowledgement");
        Names(acknowledgement).ShouldBe(["on", "channel", "note", "recordedBy", "recordedAt"]);
        acknowledgement.GetProperty("on").GetString().ShouldBe($"{Today.AddDays(1):yyyy-MM-dd}");
        acknowledgement.GetProperty("channel").GetString().ShouldBe("Phone");
        acknowledgement.GetProperty("note").GetString().ShouldBe("Received, thank you.");
        acknowledgement.GetProperty("recordedBy").GetProperty("name").GetString().ShouldNotBe(world.Adviser.Name);
        var second = await CustodialHttp.ErrorsAsync(await ActAsync(admin, customer, id, "acknowledgement", body.DeepClone().AsObject()));
        second.Keys.ShouldBe(["Acknowledgement"]);
        second["Acknowledgement"].ShouldBe(["The disclosure line has an acknowledgement."]);
    }

    [Test]
    public async Task AWrongAcknowledgement_Returns400_AtItsKey()
    {
        var world = await WrittenAsync();
        var customer = world.Customer.PublicId;
        var alex = world.AdviserToken.AccessToken;
        var id = await RecordAsync(alex, customer, LineBody(["Fees"]));
        var cases = new (string Key, Action<JsonObject> Change)[]
        {
            ("AcknowledgedOn", body => body.Remove("acknowledgedOn")),
            ("AcknowledgedOn", body => body["acknowledgedOn"] = "today"),
            ("AcknowledgedOn", body => body["acknowledgedOn"] = $"{Today.AddDays(-1):yyyy-MM-dd}"),
            ("AcknowledgedOn", body => body["acknowledgedOn"] = $"{Today.AddDays(3):yyyy-MM-dd}"),
            ("Channel", body => body.Remove("channel")),
            ("Channel", body => body["channel"] = "Fax"),
            ("Note", body => body["note"] = new string('a', 1001))
        };

        foreach (var (key, change) in cases)
        {
            var body = new JsonObject { ["acknowledgedOn"] = $"{Today:yyyy-MM-dd}", ["channel"] = "Email" };
            change(body);
            (await CustodialHttp.ErrorsAsync(await ActAsync(alex, customer, id, "acknowledgement", body))).Keys.ShouldBe([key]);
        }

        (await GetAsync(alex, LinePath(customer, id))).GetProperty("acknowledgement").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task AWithdrawnLine_KeepsWhatItHad_AndTakesNothingMore()
    {
        var world = await WrittenAsync();
        var customer = world.Customer.PublicId;
        var alex = world.AdviserToken.AccessToken;
        var id = await RecordAsync(alex, customer, LineBody(["Fees"]));
        foreach (var note in new[] { null, " ", new string('a', 1001) })
        {
            (await CustodialHttp.ErrorsAsync(await ActAsync(alex, customer, id, "withdraw", new JsonObject { ["note"] = note })))
                .Keys.ShouldBe(["Note"]);
        }

        await ActAsync(alex, customer, id, "withdraw", new JsonObject { ["note"] = " Under the wrong customer. " })
            .ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await GetAsync(alex, LinePath(customer, id));
        Column(item.GetProperty("statement").GetProperty("sections"), "section").ShouldBe(["Fees"]);
        Names(item.GetProperty("withdrawn")).ShouldBe(["by", "at", "note"]);
        item.GetProperty("withdrawn").GetProperty("by").GetProperty("name").GetString().ShouldBe(world.Adviser.Name);
        item.GetProperty("withdrawn").GetProperty("note").GetString().ShouldBe("Under the wrong customer.");
        (await CustodialHttp.ErrorsAsync(await ActAsync(alex, customer, id, "withdraw", new JsonObject { ["note"] = "Again." })))
            .Keys.ShouldBe(["Status"]);
        var body = new JsonObject { ["acknowledgedOn"] = $"{Today:yyyy-MM-dd}", ["channel"] = "Email" };
        (await CustodialHttp.ErrorsAsync(await ActAsync(alex, customer, id, "acknowledgement", body))).Keys.ShouldBe(["Status"]);
    }

    [Test]
    public async Task ManyAtOnce_StoreOneAcknowledgementAndOneWithdrawal()
    {
        var world = await WrittenAsync();
        var customer = world.Customer.PublicId;
        var alex = world.AdviserToken.AccessToken;
        var id = await RecordAsync(alex, customer, LineBody(["Fees"]));

        var acknowledged = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => ActAsync(
            alex, customer, id, "acknowledgement",
            new JsonObject { ["acknowledgedOn"] = $"{Today:yyyy-MM-dd}", ["channel"] = "Email" })));
        var withdrawn = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => ActAsync(
            alex, customer, id, "withdraw", new JsonObject { ["note"] = "Twice." })));

        acknowledged.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 400, 400]);
        withdrawn.Select(response => (int)response.StatusCode).Order().ShouldBe([204, 400, 400]);
    }

    [Test]
    public async Task TheTwoActions_AreForAPersonWhoMayWriteTheLine()
    {
        var north = await WrittenAsync();
        var south = await WrittenAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var id = await RecordAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, LineBody(["Fees"]));
        var actions = new (string Name, Func<JsonObject> Body)[]
        {
            ("acknowledgement", () => new JsonObject { ["acknowledgedOn"] = $"{Today:yyyy-MM-dd}", ["channel"] = "Email" }),
            ("withdraw", () => new JsonObject { ["note"] = "Under the wrong customer." })
        };

        foreach (var (name, body) in actions)
        {
            await ActAsync(null, north.OtherCustomer.PublicId, id, name, body()).ShouldBeAsync(HttpStatusCode.Unauthorized);
            foreach (var token in new[] { officer, north.OtherCustomerToken.AccessToken, system })
            {
                await ActAsync(token, north.OtherCustomer.PublicId, id, name, body()).ShouldBeAsync(HttpStatusCode.Forbidden);
            }

            // Another Adviser, another Tenant, another Customer in the path, and an unknown line.
            await ActAsync(north.AdviserToken.AccessToken, north.OtherCustomer.PublicId, id, name, body())
                .ShouldBeAsync(HttpStatusCode.NotFound);
            await ActAsync(south.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, id, name, body())
                .ShouldBeAsync(HttpStatusCode.NotFound);
            await ActAsync(north.TenantAdmin.AccessToken, north.Customer.PublicId, id, name, body())
                .ShouldBeAsync(HttpStatusCode.NotFound);
            await ActAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, Guid.NewGuid(), name, body())
                .ShouldBeAsync(HttpStatusCode.NotFound);
            var more = body();
            more["rowVersion"] = null;
            await ActAsync(north.TenantAdmin.AccessToken, north.OtherCustomer.PublicId, id, name, more)
                .ShouldBeAsync(HttpStatusCode.BadRequest);
        }
    }

    private static Task<HttpResponseMessage> ActAsync(
        string? accessToken, Guid customerId, Guid lineId, string action, JsonObject body) =>
        Send(HttpMethod.Post, $"{LinePath(customerId, lineId)}/{action}", accessToken, body);
}
