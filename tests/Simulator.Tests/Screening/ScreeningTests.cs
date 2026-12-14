using System.Net;
using System.Text.Json;
using MyWealthV2.Simulator.Tests.Control;
using MyWealthV2.Simulator.Tests.Hosting;
using MyWealthV2.Simulator.Tests.Market;

namespace MyWealthV2.Simulator.Tests.Screening;

/// <summary>Due-diligence-screening R47 to R55: the simulator's screening provider.</summary>
public class ScreeningTests
{
    private SimulatorFactory _factory = null!;
    private HttpClient _control = null!;
    private HttpClient _party = null!;

    [OneTimeSetUp]
    public void StartHost()
    {
        _factory = new SimulatorFactory();
        _control = _factory.SessionClient();
        _party = _factory.PartyClient();
    }

    [OneTimeTearDown]
    public void StopHost()
    {
        _party.Dispose();
        _control.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task ResetState()
    {
        _factory.Clock.Set(TestClock.Start);
        await Sql.ExecuteAsync(SimulatorTestSetup.ConnectionString, ScreeningHttp.ResetScreening);
    }

    private static async Task<string> PrefixAsync() => (await MarketHttp.WorldIdAsync()).ToString("N");

    [Test]
    public async Task Script0015_IsApplied() =>
        (await Sql.ReadAsync(SimulatorTestSetup.ConnectionString,
            "SELECT COUNT(*) FROM [SchemaVersions] WHERE [ScriptName] = N'0015_screening.sql';")).Single()[0].ShouldBe(1);

    [Test]
    public async Task AnEntry_IsAdded_Listed_AndRemoved_AndAfterwardsNoCheckReturnsIt()
    {
        var prefix = await PrefixAsync();

        var id = await ScreeningHttp.AddOkAsync(_control, firstName: "Sam", dateOfBirth: "1961-05-02");

        id.ShouldBe($"{prefix}-SE1");
        var listed = (await ScreeningHttp.GetAsync(_control, "/control/screening/entries")).GetProperty("items").EnumerateArray().Single();
        listed.GetProperty("id").GetString().ShouldBe(id);
        listed.GetProperty("kind").GetString().ShouldBe("PoliticallyExposedPerson");
        listed.GetProperty("familyName").GetString().ShouldBe("Rivers");
        listed.GetProperty("firstName").GetString().ShouldBe("Sam");
        listed.GetProperty("dateOfBirth").GetString().ShouldBe("1961-05-02");
        listed.GetProperty("removed").GetBoolean().ShouldBeFalse();
        (await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check())).GetProperty("hits").GetArrayLength().ShouldBe(1);

        (await _control.PostJsonAsync($"/control/screening/entries/{id}/remove", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ScreeningHttp.GetAsync(_control, "/control/screening/entries")).GetProperty("items").EnumerateArray().Single()
            .GetProperty("removed").GetBoolean().ShouldBeTrue();
        (await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check("5f0c1e1e-0000-4000-8000-000000000002")))
            .GetProperty("hits").GetArrayLength().ShouldBe(0);
        (await _control.PostJsonAsync($"/control/screening/entries/{prefix}-SE9/remove", "{}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("kind", "AdverseMedia")]
    [TestCase("familyName", null)]
    [TestCase("familyName", " ")]
    [TestCase("listName", null)]
    [TestCase("dateOfBirth", "02/05/1961")]
    [TestCase("country", "nz")]
    public async Task AnEntryOutsideTheRules_IsRefused(string field, string? value)
    {
        var entry = new Dictionary<string, object?>
        {
            ["kind"] = "Sanctions", ["familyName"] = "Rivers", ["firstName"] = null, ["dateOfBirth"] = null, ["country"] = "NZ",
            ["listName"] = "Sample consolidated list", ["detail"] = null
        };
        entry[field] = value;

        (await ScreeningHttp.AddAsync(_control, entry)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AnEntryMatches_ByTheFamilyName_AndTheFirstNameWhenItHasOne_WithoutRegardToCaseAndSpaces()
    {
        await ScreeningHttp.AddOkAsync(_control, familyName: "Rivers");
        await ScreeningHttp.AddOkAsync(_control, familyName: "  rivers ", firstName: "SAM");
        await ScreeningHttp.AddOkAsync(_control, familyName: "Rivers", firstName: "Samuel");
        await ScreeningHttp.AddOkAsync(_control, familyName: "Rivers Lee");
        await ScreeningHttp.AddOkAsync(_control, familyName: "Van  Der Berg");

        var rivers = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check(familyName: "RIVERS", middleNames: "Anything"));
        var berg = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check("5f0c1e1e-0000-4000-8000-000000000002", familyName: " van der   berg "));

        var prefix = await PrefixAsync();
        rivers.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("id").GetString())
            .ShouldBe([$"{prefix}-SE1", $"{prefix}-SE2"]);
        berg.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("id").GetString()).ShouldBe([$"{prefix}-SE5"]);
    }

    [Test]
    public async Task TheScore_ReadsTheDateOfBirth_AndTheHitsAreSortedByScoreThenNumber()
    {
        await ScreeningHttp.AddOkAsync(_control, dateOfBirth: "1961-05-02");
        await ScreeningHttp.AddOkAsync(_control);
        await ScreeningHttp.AddOkAsync(_control, firstName: "Sam", dateOfBirth: "1990-08-12", kind: "Sanctions", listName: "Sample consolidated list");

        var answer = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());

        var prefix = await PrefixAsync();
        var hits = answer.GetProperty("hits").EnumerateArray().ToArray();
        hits.Select(hit => (hit.GetProperty("id").GetString(), hit.GetProperty("score").GetInt32()))
            .ShouldBe([($"{prefix}-SE3", 100), ($"{prefix}-SE2", 70), ($"{prefix}-SE1", 40)]);
        var first = hits[0];
        first.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["id", "kind", "name", "dateOfBirth", "country", "listName", "detail", "score"], ignoreOrder: true);
        first.GetProperty("kind").GetString().ShouldBe("Sanctions");
        first.GetProperty("name").GetString().ShouldBe("Sam Rivers");
        first.GetProperty("listName").GetString().ShouldBe("Sample consolidated list");
        hits[1].GetProperty("name").GetString().ShouldBe("Rivers");
        hits[1].GetProperty("dateOfBirth").ValueKind.ShouldBe(JsonValueKind.Null);
        answer.GetProperty("reference").GetString().ShouldBe($"{prefix}-SC1");
        answer.GetProperty("more").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task AtMost50Hits_AreReturned_AndMoreSaysThereWereMore()
    {
        var values = string.Join(",", Enumerable.Range(1, 51).Select(index =>
            $"(N'many-{index}', 0, NULL, N'Many', NULL, NULL, N'Sample list', NULL, SYSDATETIMEOFFSET(), NULL)"));
        await Sql.ExecuteAsync(SimulatorTestSetup.ConnectionString, $"""
            INSERT INTO [ScreeningEntries] ([EntryId], [Kind], [FirstName], [FamilyName], [DateOfBirth], [Country], [ListName], [Detail], [AddedAt], [RemovedAt])
            VALUES {values};
            """);

        var answer = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check(familyName: "Many"));

        answer.GetProperty("hits").GetArrayLength().ShouldBe(50);
        answer.GetProperty("more").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task TheSameCheckTwice_ReturnsTheStoredAnswer_AfterTheListsChanged_AndAnotherBodyIs409()
    {
        await ScreeningHttp.AddOkAsync(_control);
        var first = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());
        await ScreeningHttp.AddOkAsync(_control, firstName: "Sam");

        var again = await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());
        var other = await ScreeningHttp.CheckAsync(_party, ScreeningHttp.Check(familyName: "Other"));

        again.GetRawText().ShouldBe(first.GetRawText());
        other.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ScreeningHttp.GetAsync(_control, "/control/screening")).GetProperty("checks").GetInt32().ShouldBe(1);
    }

    [TestCase("""{ "checkId": "", "familyName": "Rivers", "dateOfBirth": "1990-08-12" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": " ", "dateOfBirth": "1990-08-12" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": "Rivers", "dateOfBirth": "12/08/1990" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": "Rivers" }""")]
    public async Task ACheckOutsideTheRules_Is400(string body)
    {
        (await ScreeningHttp.CheckAsync(_party, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task WhileUnavailable_ACheckIs503_AndStoresNothing_AndAMissingKeyIs401First()
    {
        (await ScreeningHttp.SetModeAsync(_control, "Unavailable")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await ScreeningHttp.CheckAsync(_party, ScreeningHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using var anonymous = _factory.PartyClient(apiKey: null);
        (await ScreeningHttp.CheckAsync(anonymous, ScreeningHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var state = await ScreeningHttp.GetAsync(_control, "/control/screening");
        state.GetProperty("mode").GetString().ShouldBe("Unavailable");
        state.GetProperty("checks").GetInt32().ShouldBe(0);
        (await ScreeningHttp.SetModeAsync(_control, "Maybe")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ScreeningHttp.SetModeAsync(_control, "Answer")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ScreeningHttp.CheckAsync(_party, ScreeningHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task TheChecks_AreListedNewestFirst_WithTheCountsOnTheState()
    {
        await ScreeningHttp.AddOkAsync(_control);
        await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check("5f0c1e1e-0000-4000-8000-000000000002", familyName: "Lee"));

        var checks = (await ScreeningHttp.GetAsync(_control, "/control/screening/checks")).GetProperty("items").EnumerateArray().ToArray();

        checks.Select(check => check.GetProperty("familyName").GetString()).ShouldBe(["Lee", "Rivers"]);
        checks[1].GetProperty("hits").GetInt32().ShouldBe(1);
        var state = await ScreeningHttp.GetAsync(_control, "/control/screening");
        (state.GetProperty("mode").GetString(), state.GetProperty("entries").GetInt32(), state.GetProperty("checks").GetInt32())
            .ShouldBe(("Answer", 1, 2));
    }

    [Test]
    public async Task TheControlActions_AreLogged_AndACheckIsNot()
    {
        var before = await LogCountAsync();
        var id = await ScreeningHttp.AddOkAsync(_control);
        await _control.PostJsonAsync($"/control/screening/entries/{id}/remove", "{}");
        await ScreeningHttp.SetModeAsync(_control, "Unavailable");
        await ScreeningHttp.SetModeAsync(_control, "Answer");
        await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());

        var actions = (await Sql.ReadAsync(SimulatorTestSetup.ConnectionString,
                $"SELECT [Action] FROM [ControlLog] ORDER BY [Id] OFFSET {before} ROWS"))
            .Select(row => (string)row[0]).ToArray();

        actions.ShouldBe(["ScreeningEntryAdded", "ScreeningEntryRemoved", "ScreeningModeChanged", "ScreeningModeChanged"]);
    }

    [Test]
    public async Task AReset_EmptiesTheEntriesAndTheChecks_AndSetsTheModeBack()
    {
        await ScreeningHttp.AddOkAsync(_control);
        await ScreeningHttp.CheckOkAsync(_party, ScreeningHttp.Check());
        await ScreeningHttp.SetModeAsync(_control, "Unavailable");

        (await _control.PostJsonAsync("/control/reset", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var state = await ScreeningHttp.GetAsync(_control, "/control/screening");
        (state.GetProperty("mode").GetString(), state.GetProperty("entries").GetInt32(), state.GetProperty("checks").GetInt32())
            .ShouldBe(("Answer", 0, 0));
    }

    private static async Task<int> LogCountAsync() =>
        (int)(await Sql.ReadAsync(SimulatorTestSetup.ConnectionString, "SELECT COUNT(*) FROM [ControlLog]")).Single()[0];
}
