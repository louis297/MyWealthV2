using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.AdvisoryFees;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users.ComplianceOfficers;
using static MyWealthV2.Application.FunctionalTests.Disclosure.DisclosureHttp;

namespace MyWealthV2.Application.FunctionalTests.Disclosure;

/// <summary>Advice-disclosure R1, R24 to R28 and R36: what a Customer has been given, worked out at each read, with the example
/// of its §1.1.</summary>
[Parallelizable]
public class CustomerDisclosuresTests : TestBase
{
    private static readonly string[] FirstStage = ["Products", "Limits", "Fees", "Conflicts"];

    [Test]
    public async Task ACustomerOfAFirmThatWroteNothing_ReadsIncomplete_WithNoSectionAndNoLine()
    {
        var world = await NominatedWorld.CreateAsync();

        var item = await ReadAsync(world);

        Names(item).ShouldBe(["statementVersion", "natureAndScope", "advice", "sections", "adviser", "lines"]);
        item.GetProperty("statementVersion").GetInt32().ShouldBe(0);
        Stages(item).ShouldBe(("Incomplete", "Incomplete"));
        item.GetProperty("sections").GetArrayLength().ShouldBe(0);
        item.GetProperty("adviser").GetRawText().ShouldBe(
            $$"""{"person":{"id":"{{world.Adviser.PublicId}}","name":"{{world.Adviser.Name}}"},"version":0,"financialAdviser":null,"reliability":null,"state":"NoStatement","changedIn":null,"given":null}""");
        item.GetProperty("lines").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task TheTwoStages_AreCompletedByTheirLines_AndEachSectionNamesItsLine()
    {
        var world = await WrittenAsync();
        var alex = world.AdviserToken.AccessToken;
        var first = await RecordAsync(
            alex, world.Customer.PublicId, LineBody(FirstStage, 1, world.Adviser.PublicId, 1));

        var item = await ReadAsync(world);
        Stages(item).ShouldBe(("Complete", "Incomplete"));
        item.GetProperty("statementVersion").GetInt32().ShouldBe(1);
        Column(item.GetProperty("sections"), "section").ShouldBe(Six);
        Column(item.GetProperty("sections"), "state").ShouldBe(["Given", "Given", "Given", "Given", "NotGiven", "NotGiven"]);
        item.GetProperty("sections")[0].GetRawText().ShouldBe(
            $$"""{"section":"Products","stage":"NatureAndScope","state":"Given","changedIn":1,"given":{"lineId":"{{first}}","statementVersion":1,"givenOn":"{{Today:yyyy-MM-dd}}"},"changes":[]}""");
        item.GetProperty("sections")[2].GetRawText().ShouldBe(
            $$"""{"section":"Fees","stage":"NatureAndScope","state":"Given","changedIn":1,"given":{"lineId":"{{first}}","statementVersion":1,"givenOn":"{{Today:yyyy-MM-dd}}"},"changes":[],"feeScheduleChangedOn":null}""");
        item.GetProperty("sections")[4].GetRawText().ShouldBe(
            """{"section":"Complaints","stage":"Advice","state":"NotGiven","changedIn":1,"given":null,"changes":[]}""");
        item.GetProperty("adviser").GetRawText().ShouldBe(
            $$$"""{"person":{"id":"{{{world.Adviser.PublicId}}}","name":"{{{world.Adviser.Name}}}"},"version":1,"financialAdviser":true,"reliability":"Censured on 1 March 2026.","state":"Given","changedIn":1,"given":{"lineId":"{{{first}}}","adviserVersion":1,"givenOn":"{{{Today:yyyy-MM-dd}}}"}}""");

        await RecordAsync(alex, world.Customer.PublicId, LineBody(["Complaints", "Duties"]));
        Stages(await ReadAsync(world)).ShouldBe(("Complete", "Complete"));
    }

    [Test]
    public async Task AMaterialChange_ReadsChangedWithItsNote_AndOnlyThatSectionIsGivenAgain()
    {
        var world = await WrittenAsync();
        var alex = world.AdviserToken.AccessToken;
        await RecordAsync(alex, world.Customer.PublicId, LineBody(FirstStage, 1, world.Adviser.PublicId, 1));
        await WriteStatementAsync(world.Tenant.PublicId, 1, materialChanges: ["Fees"], changeNote: FeeChange);
        await WriteStatementAsync(world.Tenant.PublicId, 2);

        var item = await ReadAsync(world);
        Stages(item).ShouldBe(("Incomplete", "Incomplete"));
        item.GetProperty("statementVersion").GetInt32().ShouldBe(3);
        Column(item.GetProperty("sections"), "state").ShouldBe(["Given", "Given", "Changed", "Given", "NotGiven", "NotGiven"]);
        var changes = item.GetProperty("sections")[2].GetProperty("changes");
        Names(changes[0]).ShouldBe(["version", "writtenAt", "changeNote"]);
        Column(changes, "version").ShouldBe(["2"]);
        Column(changes, "changeNote").ShouldBe([FeeChange]);

        await RecordAsync(alex, world.Customer.PublicId, LineBody(["Fees"], 3));
        item = await ReadAsync(world);
        Stages(item).Item1.ShouldBe("Complete");
        item.GetProperty("sections")[2].GetProperty("changes").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task ANewAdviser_AndAChangedStatementOfTheAdviser_AreGivenAgain()
    {
        var world = await WrittenAsync();
        var admin = world.TenantAdmin.AccessToken;
        await RecordAsync(admin, world.Customer.PublicId, LineBody(FirstStage, 1, world.Adviser.PublicId, 1));
        await WriteAdviserAsync(admin, world.Adviser.PublicId, 1, material: true);
        (await ReadAsync(world)).GetProperty("adviser").GetProperty("state").GetString().ShouldBe("Changed");
        await RecordAsync(admin, world.Customer.PublicId, LineBody([], null, world.Adviser.PublicId, 2));
        Stages(await ReadAsync(world)).Item1.ShouldBe("Complete");

        var bob = await PublicIdAsync(world.OtherCustomer.AdviserId!.Value);
        await WriteAdviserAsync(admin, bob, 0);
        await ReassignAsync(world.Customer.PublicId, world.OtherCustomer.AdviserId!.Value);

        var item = await ReadAsync(world);
        item.GetProperty("adviser").GetProperty("person").GetProperty("id").GetGuid().ShouldBe(bob);
        item.GetProperty("adviser").GetProperty("state").GetString().ShouldBe("NotGiven");
        Stages(item).Item1.ShouldBe("Incomplete");
    }

    [Test]
    public async Task ANewAdvisoryFeeSchedule_IsMarkedOnFees_AndChangesNoState()
    {
        var world = await WrittenAsync();
        await WrittenOnAsync(world.Tenant.Id, 1, Today.AddDays(-9));
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-20), AdvisoryFeeDb.S1);
        await RecordAsync(
            world.AdviserToken.AccessToken, world.Customer.PublicId, LineBody(["Fees"], givenOn: Today.AddDays(-5)));
        (await MarkAsync()).ShouldBeNull();

        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(-2), AdvisoryFeeDb.S2);
        await AdvisoryFeeDb.InsertScheduleAsync(world.Tenant.Id, "NZD", Today.AddDays(2), AdvisoryFeeDb.S1);

        (await MarkAsync()).ShouldBe($"{Today.AddDays(-2):yyyy-MM-dd}");
        (await ReadAsync(world)).GetProperty("sections")[2].GetProperty("state").GetString().ShouldBe("Given");

        async Task<string?> MarkAsync() =>
            (await ReadAsync(world)).GetProperty("sections")[2].GetProperty("feeScheduleChangedOn").GetString();
    }

    [Test]
    public async Task TheLines_AreListedWithoutTheirTexts_TheLatestDayFirst_WithdrawnOnesToo()
    {
        var world = await WrittenAsync();
        await WrittenOnAsync(world.Tenant.Id, 1, Today.AddDays(-9));
        await AdviserWrittenOnAsync(world.Adviser.Id, 1, Today.AddDays(-9));
        var alex = world.AdviserToken.AccessToken;
        var customer = world.Customer.PublicId;
        var older = await RecordAsync(
            alex, customer, LineBody(FirstStage, 1, world.Adviser.PublicId, 1, Today.AddDays(-5)));
        var newer = await RecordAsync(alex, customer, LineBody(["Duties"], givenOn: Today.AddDays(-1)));
        var middle = await RecordAsync(alex, customer, LineBody([], null, world.Adviser.PublicId, 1, Today.AddDays(-3)));
        await Send(HttpMethod.Post, $"{LinePath(customer, newer)}/withdraw", alex, new JsonObject { ["note"] = "Twice." })
            .ShouldBeAsync(HttpStatusCode.NoContent);
        await Send(HttpMethod.Post, $"{LinePath(customer, older)}/acknowledgement", alex, new JsonObject
        {
            ["acknowledgedOn"] = $"{Today.AddDays(-4):yyyy-MM-dd}", ["channel"] = "Email"
        }).ShouldBeAsync(HttpStatusCode.NoContent);

        var item = await ReadAsync(world);

        var lines = item.GetProperty("lines");
        Column(lines, "id").ShouldBe([$"{newer}", $"{middle}", $"{older}"]);
        Names(lines[0]).ShouldBe(
        [
            "id", "givenOn", "channel", "inWriting", "writtenOffered", "statementVersion", "sections", "adviser", "acknowledgedOn",
            "withdrawn", "recordedBy", "recordedAt"
        ]);
        Column(lines, "withdrawn").ShouldBe(["True", "False", "False"]);
        Column(lines, "statementVersion").ShouldBe(["1", null, "1"]);
        Column(lines, "acknowledgedOn").ShouldBe([null, null, $"{Today.AddDays(-4):yyyy-MM-dd}"]);
        Texts(lines[2].GetProperty("sections")).ShouldBe(FirstStage);
        lines[2].GetProperty("adviser").GetRawText().ShouldBe(
            $$"""{"id":"{{world.Adviser.PublicId}}","name":"{{world.Adviser.Name}}","version":1}""");
        lines[0].GetProperty("adviser").ValueKind.ShouldBe(JsonValueKind.Null);

        // The withdrawn line counts for nothing.
        item.GetProperty("sections")[5].GetProperty("state").GetString().ShouldBe("NotGiven");
    }

    [Test]
    public async Task TheScopeOfACustomerRoute_HoldsHereToo()
    {
        var north = await WrittenAsync();
        var south = await WrittenAsync("South Advisory", "south-advisory");
        var (_, officer) = await ComplianceFixture.OfficerAsync(north.Tenant);
        var system = (await AccountHttp.SignInSystemAdmin()).AccessToken;
        var path = LinesPath(north.OtherCustomer.PublicId);

        await Send(HttpMethod.Get, path, null).ShouldBeAsync(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { north.TenantAdmin.AccessToken, officer })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.OK);
        }

        foreach (var token in new[] { north.OtherCustomerToken.AccessToken, system })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.Forbidden);
        }

        foreach (var token in new[] { north.AdviserToken.AccessToken, south.TenantAdmin.AccessToken })
        {
            await Send(HttpMethod.Get, path, token).ShouldBeAsync(HttpStatusCode.NotFound);
        }

        await Send(HttpMethod.Get, LinesPath(north.Adviser.PublicId), north.TenantAdmin.AccessToken)
            .ShouldBeAsync(HttpStatusCode.NotFound);
    }

    private static Task<JsonElement> ReadAsync(NominatedWorld world) =>
        GetAsync(world.TenantAdmin.AccessToken, LinesPath(world.Customer.PublicId));

    private static (string?, string?) Stages(JsonElement item) =>
        (item.GetProperty("natureAndScope").GetString(), item.GetProperty("advice").GetString());
}
