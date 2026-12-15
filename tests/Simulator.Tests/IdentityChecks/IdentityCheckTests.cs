using System.Net;
using System.Text.Json;
using MyWealthV2.Simulator.Tests.Control;
using MyWealthV2.Simulator.Tests.Hosting;
using MyWealthV2.Simulator.Tests.Market;

namespace MyWealthV2.Simulator.Tests.IdentityChecks;

/// <summary>Due-diligence-identity-checks R36 to R44: the simulator's identity check provider.</summary>
public class IdentityCheckTests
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
        await Sql.ExecuteAsync(SimulatorTestSetup.ConnectionString, IdentityCheckHttp.ResetIdentityChecks);
    }

    private static async Task<string> PrefixAsync() => (await MarketHttp.WorldIdAsync()).ToString("N");

    [Test]
    public async Task Script0016_IsApplied() =>
        (await Sql.ReadAsync(SimulatorTestSetup.ConnectionString,
            "SELECT COUNT(*) FROM [SchemaVersions] WHERE [ScriptName] = N'0016_identity_checks.sql';")).Single()[0].ShouldBe(1);

    [Test]
    public async Task ARecord_IsAdded_Listed_AndRemoved_AndAfterwardsNoCheckReadsIt()
    {
        var prefix = await PrefixAsync();

        var id = await IdentityCheckHttp.AddOkAsync(_control, documentType: "Passport", issuingCountry: "NZ", documentNumber: "LN112233",
            detail: "Sample entry: an invented person.");

        id.ShouldBe($"{prefix}-IR1");
        var listed = (await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks/records")).GetProperty("items")
            .EnumerateArray().Single();
        listed.GetProperty("id").GetString().ShouldBe(id);
        listed.GetProperty("source").GetString().ShouldBe("Sample credit file");
        listed.GetProperty("familyName").GetString().ShouldBe("Ngata");
        listed.GetProperty("firstName").GetString().ShouldBe("Casey");
        listed.GetProperty("dateOfBirth").GetString().ShouldBe("1992-11-03");
        listed.GetProperty("documentNumber").GetString().ShouldBe("LN112233");
        listed.GetProperty("removed").GetBoolean().ShouldBeFalse();
        IdentityCheckHttp.Result(await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check()), "Sample credit file")
            .ShouldBe(("Matched", "Matched", "NotChecked", "Sample entry: an invented person."));

        (await _control.PostJsonAsync($"/control/identity-checks/records/{id}/remove", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks/records")).GetProperty("items").EnumerateArray().Single()
            .GetProperty("removed").GetBoolean().ShouldBeTrue();
        (await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check("c41a1e1e-0000-4000-8000-000000000002")))
            .GetProperty("results").GetArrayLength().ShouldBe(0);
        (await _control.PostJsonAsync($"/control/identity-checks/records/{prefix}-IR9/remove", "{}")).StatusCode
            .ShouldBe(HttpStatusCode.NotFound);
    }

    [TestCase("source", null)]
    [TestCase("source", " ")]
    [TestCase("familyName", null)]
    [TestCase("dateOfBirth", null)]
    [TestCase("dateOfBirth", "03/11/1992")]
    [TestCase("documentType", "Passport")]
    [TestCase("issuingCountry", "nz")]
    public async Task ARecordOutsideTheRules_IsRefused(string field, string? value)
    {
        var record = new Dictionary<string, object?>
        {
            ["source"] = "Sample credit file", ["familyName"] = "Ngata", ["firstName"] = null, ["dateOfBirth"] = "1992-11-03",
            ["documentType"] = null, ["issuingCountry"] = null, ["documentNumber"] = null, ["detail"] = null
        };
        record[field] = value;
        if (field == "issuingCountry")
        {
            record["documentType"] = "Passport";
            record["documentNumber"] = "LN112233";
        }

        (await IdentityCheckHttp.AddAsync(_control, record)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task TheName_IsComparedWithoutRegardToCaseAndSpaces_ARecordWithNoFirstNameFitsAny_AndMiddleNamesAreNotCompared()
    {
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample one", familyName: "  ngata ", firstName: "CASEY");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample two", familyName: "Ngata", firstName: null);
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample three", familyName: "Van  Der Berg", firstName: "Casey");

        var ngata = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check(middleNames: "Anything", familyName: "NGATA"));
        var berg = await IdentityCheckHttp.CheckOkAsync(_party,
            IdentityCheckHttp.Check("c41a1e1e-0000-4000-8000-000000000002", familyName: " van der   berg "));

        IdentityCheckHttp.Result(ngata, "Sample one").ShouldBe(("Matched", "Matched", "NotChecked", null));
        IdentityCheckHttp.Result(ngata, "Sample two").ShouldBe(("Matched", "Matched", "NotChecked", null));
        IdentityCheckHttp.Result(ngata, "Sample three").ShouldBe(("NotMatched", "NotChecked", "NotChecked", null));
        IdentityCheckHttp.Result(berg, "Sample three").ShouldBe(("Matched", "Matched", "NotChecked", null));
    }

    [Test]
    public async Task AnotherDateOfBirth_IsNotMatched_AndTheCandidateWithTheDateOfBirthComesFirst()
    {
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample other date", dateOfBirth: "1992-03-11", detail: "Other date.");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample both", dateOfBirth: "1979-02-08", detail: "First added.");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample both", dateOfBirth: "1992-11-03", detail: "Same date.");

        var answer = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check());

        IdentityCheckHttp.Result(answer, "Sample other date").ShouldBe(("Matched", "NotMatched", "NotChecked", "Other date."));
        IdentityCheckHttp.Result(answer, "Sample both").ShouldBe(("Matched", "Matched", "NotChecked", "Same date."));
    }

    [Test]
    public async Task ADocument_IsMatchedByItsLettersAndDigits_NotMatchedByAnotherNumber_AndNotCheckedByAnotherTypeOrCountry()
    {
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample passport register", familyName: "Other", firstName: "Person",
            dateOfBirth: "1970-01-01", documentType: "Passport", issuingCountry: "NZ", documentNumber: "ln-112 233");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample other number", documentType: "Passport", issuingCountry: "NZ",
            documentNumber: "LN999999");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample licence register", documentType: "DriverLicence",
            issuingCountry: "NZ", documentNumber: "LN112233");
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample other country", documentType: "Passport",
            issuingCountry: "AU", documentNumber: "LN112233");

        var answer = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check(document: IdentityCheckHttp.Passport()));

        // The candidate of a matched document is its record, whatever its name says.
        IdentityCheckHttp.Result(answer, "Sample passport register").ShouldBe(("NotMatched", "NotMatched", "Matched", null));
        IdentityCheckHttp.Result(answer, "Sample other number").ShouldBe(("Matched", "Matched", "NotMatched", null));
        IdentityCheckHttp.Result(answer, "Sample licence register").ShouldBe(("Matched", "Matched", "NotChecked", null));
        IdentityCheckHttp.Result(answer, "Sample other country").ShouldBe(("Matched", "Matched", "NotChecked", null));
    }

    [Test]
    public async Task TheResults_AreSortedBySource_AtMost10_WithTheReference_AndTheShape()
    {
        foreach (var index in Enumerable.Range(0, 11).Reverse())
        {
            await IdentityCheckHttp.AddOkAsync(_control, source: $"Sample source {index:00}");
        }

        var answer = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check());

        var prefix = await PrefixAsync();
        answer.GetProperty("reference").GetString().ShouldBe($"{prefix}-IC1");
        var results = answer.GetProperty("results").EnumerateArray().ToArray();
        results.Select(result => result.GetProperty("source").GetString())
            .ShouldBe(Enumerable.Range(0, 10).Select(index => $"Sample source {index:00}"));
        results[0].EnumerateObject().Select(property => property.Name)
            .ShouldBe(["source", "name", "dateOfBirth", "document", "detail"], ignoreOrder: true);
    }

    [Test]
    public async Task TheSameCheckTwice_ReturnsTheStoredAnswer_AfterTheRecordsChanged_AndAnotherBodyIs409()
    {
        await IdentityCheckHttp.AddOkAsync(_control);
        var first = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check(document: IdentityCheckHttp.Passport()));
        await IdentityCheckHttp.AddOkAsync(_control, source: "Sample second source");

        var again = await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check(document: IdentityCheckHttp.Passport()));
        var otherName = await IdentityCheckHttp.CheckAsync(_party, IdentityCheckHttp.Check(familyName: "Other", document: IdentityCheckHttp.Passport()));
        var otherNumber = await IdentityCheckHttp.CheckAsync(_party, IdentityCheckHttp.Check(document: IdentityCheckHttp.Passport("LN000000")));

        again.GetRawText().ShouldBe(first.GetRawText());
        otherName.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        otherNumber.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks")).GetProperty("checks").GetInt32().ShouldBe(1);
    }

    [Test]
    public async Task TheStoredCheck_KeepsTheNumberMaskedToItsLastFour_AndNowhereInFull()
    {
        await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check(document: IdentityCheckHttp.Passport()));

        var rows = await Sql.ReadAsync(SimulatorTestSetup.ConnectionString,
            "SELECT [DocumentType], [IssuingCountry], [DocumentNumberMasked], [Answer], CONVERT(nvarchar(max), [BodyHash], 2) FROM [IdentityChecks]");
        var row = rows.ShouldHaveSingleItem();
        ((string)row[0], (string)row[1], (string)row[2]).ShouldBe(("Passport", "NZ", "****2233"));
        row.Select(value => value?.ToString() ?? string.Empty).ShouldAllBe(text => !text.Contains("LN112233"));
        var listed = (await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks/checks")).GetRawText();
        listed.ShouldNotContain("LN112233");
        listed.ShouldContain("****2233");
    }

    [TestCase("""{ "checkId": "", "familyName": "Ngata", "dateOfBirth": "1992-11-03" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": " ", "dateOfBirth": "1992-11-03" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": "Ngata", "dateOfBirth": "03/11/1992" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": "Ngata" }""")]
    [TestCase("""{ "checkId": "c1", "familyName": "Ngata", "dateOfBirth": "1992-11-03", "document": { "type": "Passport" } }""")]
    public async Task ACheckOutsideTheRules_Is400(string body)
    {
        (await IdentityCheckHttp.CheckAsync(_party, body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task WhileUnavailable_ACheckIs503_AndStoresNothing_AndAMissingKeyIs401First()
    {
        (await IdentityCheckHttp.SetModeAsync(_control, "Unavailable")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await IdentityCheckHttp.CheckAsync(_party, IdentityCheckHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using var anonymous = _factory.PartyClient(apiKey: null);
        (await IdentityCheckHttp.CheckAsync(anonymous, IdentityCheckHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var state = await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks");
        state.GetProperty("mode").GetString().ShouldBe("Unavailable");
        state.GetProperty("checks").GetInt32().ShouldBe(0);
        (await IdentityCheckHttp.SetModeAsync(_control, "Maybe")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await IdentityCheckHttp.SetModeAsync(_control, "Answer")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await IdentityCheckHttp.CheckAsync(_party, IdentityCheckHttp.Check())).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task TheChecks_AreListedNewestFirst_WithTheCountsOnTheState()
    {
        await IdentityCheckHttp.AddOkAsync(_control);
        await IdentityCheckHttp.AddOkAsync(_control, familyName: "Lee");
        var removed = await IdentityCheckHttp.AddOkAsync(_control, source: "Sample gone");
        await _control.PostJsonAsync($"/control/identity-checks/records/{removed}/remove", "{}");
        await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check());
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check("c41a1e1e-0000-4000-8000-000000000002", familyName: "Lee"));

        var checks = (await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks/checks")).GetProperty("items")
            .EnumerateArray().ToArray();

        checks.Select(check => check.GetProperty("familyName").GetString()).ShouldBe(["Lee", "Ngata"]);
        checks[1].GetProperty("results").GetInt32().ShouldBe(1);
        var state = await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks");
        (state.GetProperty("mode").GetString(), state.GetProperty("records").GetInt32(), state.GetProperty("sources").GetInt32(),
                state.GetProperty("checks").GetInt32())
            .ShouldBe(("Answer", 2, 1, 2));
    }

    [Test]
    public async Task TheControlActions_AreLogged_AndACheckIsNot()
    {
        var before = await LogCountAsync();
        var id = await IdentityCheckHttp.AddOkAsync(_control);
        await _control.PostJsonAsync($"/control/identity-checks/records/{id}/remove", "{}");
        await IdentityCheckHttp.SetModeAsync(_control, "Unavailable");
        await IdentityCheckHttp.SetModeAsync(_control, "Answer");
        await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check());

        var actions = (await Sql.ReadAsync(SimulatorTestSetup.ConnectionString,
                $"SELECT [Action] FROM [ControlLog] ORDER BY [Id] OFFSET {before} ROWS"))
            .Select(row => (string)row[0]).ToArray();

        actions.ShouldBe(["IdentityRecordAdded", "IdentityRecordRemoved", "IdentityCheckModeChanged", "IdentityCheckModeChanged"]);
    }

    [Test]
    public async Task AReset_EmptiesTheRecordsAndTheChecks_AndSetsTheModeBack()
    {
        await IdentityCheckHttp.AddOkAsync(_control);
        await IdentityCheckHttp.CheckOkAsync(_party, IdentityCheckHttp.Check());
        await IdentityCheckHttp.SetModeAsync(_control, "Unavailable");

        (await _control.PostJsonAsync("/control/reset", "{}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var state = await IdentityCheckHttp.GetAsync(_control, "/control/identity-checks");
        (state.GetProperty("mode").GetString(), state.GetProperty("records").GetInt32(), state.GetProperty("checks").GetInt32())
            .ShouldBe(("Answer", 0, 0));
    }

    private static async Task<int> LogCountAsync() =>
        (int)(await Sql.ReadAsync(SimulatorTestSetup.ConnectionString, "SELECT COUNT(*) FROM [ControlLog]")).Single()[0];
}
